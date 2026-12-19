using System.Numerics;
using Content.Server._CE.GOAP;
using Content.Server._CE.ZLevels.Core.Components;
using Content.Server.Station.Systems;
using Content.Shared._CE.EntityEffect;
using Content.Shared._CE.GOAP.Components;
using Content.Shared._CE.MobSpawn;
using Content.Shared._CE.Murk;
using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared._CE.ZLevels.Core.EntitySystems;
using Content.Shared.Ghost.Components;
using Content.Shared.Maps;
using Content.Shared.Mobs.Systems;
using Content.Shared.Physics;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Random;

namespace Content.Server._CE.MobSpawn;

/// <summary>
/// Places mob packs around a point: out of every player's sight, away from suppressors, where the spawn conditions pass.
/// </summary>
public sealed partial class CEMobSpawnSystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private CESharedMurkSystem _murk = default!;
    [Dependency] private CESharedZLevelsSystem _zLevels = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private CEGOAPSystem _goap = default!;
    [Dependency] private CEGOAPSleepingSystem _goapSleeping = default!;

    /// <summary>
    /// The station whose z-network holds the entity, with its spawn settings.
    /// </summary>
    public bool TryGetStation(EntityUid entity, out Entity<CEStationMobSpawnComponent> station)
    {
        if (Transform(entity).MapUid is { } map)
        {
            var query = EntityQueryEnumerator<CEStationMobSpawnComponent, CEStationZLevelsComponent>();
            while (query.MoveNext(out var uid, out var spawn, out var zLevels))
            {
                if (!TryComp<CEZMapNetworkComponent>(zLevels.ZNetworkEntity, out var network) ||
                    !network.ZLevels.ContainsValue(map))
                    continue;

                station = (uid, spawn);
                return true;
            }
        }

        // Single-level stations never get a z-network.
        if (_station.GetOwningStation(entity) is { } owner &&
            TryComp<CEStationMobSpawnComponent>(owner, out var comp))
        {
            station = (owner, comp);
            return true;
        }

        station = default;
        return false;
    }

    /// <summary>
    /// Spawns a pack of <paramref name="size"/> mobs around <paramref name="center"/> on its z-level. Returns how many
    /// found a place.
    /// </summary>
    public int SpawnPack(
        Entity<CEStationMobSpawnComponent> station,
        CEMobSpawnPrototype spawn,
        EntityCoordinates center,
        int size)
    {
        if (_transform.GetGrid(center) is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var gridComp))
            return 0;

        var grid = new Entity<MapGridComponent>(gridUid, gridComp);
        var players = GetPlayers();
        var origin = _transform.ToMapCoordinates(center).Position;

        if (!TryFindPosition(station, spawn, grid, players, origin, station.Comp.MinDistance, station.Comp.MaxDistance, out var first))
            return 0;

        var aware = _random.NextFloat() < spawn.AwareChance;
        var known = aware ? GetPlayersAround(players, center, station.Comp.ClusterRadius) : new List<EntityUid>();

        SpawnMob(station.Comp, spawn, first, known);
        var spawned = 1;
        var anchor = _transform.ToMapCoordinates(first).Position;

        for (var i = 1; i < size; i++)
        {
            if (!TryFindPosition(station, spawn, grid, players, anchor, 0f, station.Comp.PackSpread, out var coords))
                continue;

            SpawnMob(station.Comp, spawn, coords, known);
            spawned++;
        }

        return spawned;
    }

    /// <summary>
    /// Spawns a mob that stays awake and remembers where the <paramref name="known"/> players are.
    /// </summary>
    private void SpawnMob(
        CEStationMobSpawnComponent station,
        CEMobSpawnPrototype spawn,
        EntityCoordinates coords,
        List<EntityUid> known)
    {
        var mob = Spawn(spawn.Entity, coords);
        EnsureComp<CESpawnedMobComponent>(mob).LastPlayerNearby = _timing.CurTime;

        if (!TryComp<CEGOAPComponent>(mob, out var goap))
            return;

        // Born out of sight, it would fall asleep right away.
        goap.Dormant = false;
        _goapSleeping.WakeMob(mob);

        foreach (var player in known)
        {
            _goap.Remember((mob, goap), player, Transform(player).Coordinates, station.AwareMemory);
        }
    }

    private List<EntityUid> GetPlayersAround(
        List<(EntityUid Uid, EntityUid Map, Vector2 Position)> players,
        EntityCoordinates center,
        float radius)
    {
        var result = new List<EntityUid>();
        var map = _transform.GetMap(center);
        var position = _transform.ToMapCoordinates(center).Position;
        foreach (var player in players)
        {
            if (player.Map == map && Vector2.DistanceSquared(player.Position, position) <= radius * radius)
                result.Add(player.Uid);
        }

        return result;
    }

    /// <summary>
    /// Picks a random tile between the two distances from <paramref name="origin"/> where a mob may appear.
    /// </summary>
    private bool TryFindPosition(
        Entity<CEStationMobSpawnComponent> station,
        CEMobSpawnPrototype spawn,
        Entity<MapGridComponent> grid,
        List<(EntityUid Uid, EntityUid Map, Vector2 Position)> players,
        Vector2 origin,
        float minDistance,
        float maxDistance,
        out EntityCoordinates coords)
    {
        for (var attempt = 0; attempt < station.Comp.Attempts; attempt++)
        {
            var position = origin + _random.NextAngle().ToVec() * _random.NextFloat(minDistance, maxDistance);

            if (!_map.TryGetTileRef(grid, grid.Comp, position, out var tile) || tile.Tile.IsEmpty)
                continue;

            if (_turf.IsTileBlocked(tile, CollisionGroup.MobMask))
                continue;

            coords = _map.GridTileToLocal(grid, grid.Comp, tile.GridIndices);
            var mapCoords = _transform.ToMapCoordinates(coords);
            if (_transform.GetMap(coords) is not { } map)
                continue;

            if (PlayerTooClose(players, map, mapCoords.Position, station.Comp.MinDistance) ||
                Suppressed(map, mapCoords.Position) ||
                !PassesConditions(station, spawn, coords))
                continue;

            return true;
        }

        coords = default;
        return false;
    }

    private List<(EntityUid Uid, EntityUid Map, Vector2 Position)> GetPlayers()
    {
        var players = new List<(EntityUid Uid, EntityUid Map, Vector2 Position)>();
        var query = EntityQueryEnumerator<ActorComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (HasComp<GhostComponent>(uid) || _mobState.IsDead(uid) || xform.MapUid is not { } map)
                continue;

            players.Add((uid, map, _transform.GetWorldPosition(xform)));
        }

        return players;
    }

    private bool PlayerTooClose(
        List<(EntityUid Uid, EntityUid Map, Vector2 Position)> players,
        EntityUid map,
        Vector2 position,
        float distance)
    {
        foreach (var (_, playerMap, playerPosition) in players)
        {
            if (Vector2.DistanceSquared(position, playerPosition) >= distance * distance)
                continue;

            // Players see through holes to other levels of the same z-network.
            if (playerMap == map || _zLevels.TryGetZLevelOffset(map, playerMap, out _))
                return true;
        }

        return false;
    }

    private bool Suppressed(EntityUid map, Vector2 position)
    {
        var query = EntityQueryEnumerator<CEMobSpawnSuppressorComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var suppressor, out var xform))
        {
            if (!suppressor.Enabled)
                continue;

            // Murk sources are spheres across z-levels as well, so their projection fits here.
            if (!_murk.TryProjectSource(map, (uid, xform), suppressor.Radius, out var radius))
                continue;

            if (Vector2.DistanceSquared(position, _transform.GetWorldPosition(xform)) < radius * radius)
                return true;
        }

        return false;
    }

    private bool PassesConditions(EntityUid station, CEMobSpawnPrototype spawn, EntityCoordinates position)
    {
        if (spawn.Conditions.Count == 0)
            return true;

        var args = new CEEntityEffectArgs(EntityManager, station, null, Angle.Zero, 0f, null, position);
        foreach (var condition in spawn.Conditions)
        {
            if (!condition.Passes(args))
                return false;
        }

        return true;
    }
}
