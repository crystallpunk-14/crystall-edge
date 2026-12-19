using System.Numerics;
using Content.Shared._CE.DayCycle;
using Content.Shared.CCVar;
using Content.Shared.Random.Helpers;
using Robust.Shared.Configuration;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._CE.MobSpawn;

/// <summary>
/// The spawn director: players earn budget, close ones pool it, and at random moments a random part of the pool is
/// spent on mob packs around them.
/// </summary>
public sealed partial class CEMobSpawnSystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private CEDayCycleSystem _dayCycle = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<CEStationMobSpawnComponent>();
        while (query.MoveNext(out var uid, out var station))
        {
            if (_timing.CurTime < station.NextUpdate)
                continue;

            station.NextUpdate = _timing.CurTime + station.UpdateInterval;
            DespawnAbandoned(station);

            if (_cfg.GetCVar(CCVars.CEMobSpawnEnabled))
                UpdateDirector((uid, station));
        }
    }

    /// <summary>
    /// Removes living spawned mobs that every player has left behind. Corpses stay.
    /// </summary>
    private void DespawnAbandoned(CEStationMobSpawnComponent station)
    {
        var players = GetPlayers();
        var query = EntityQueryEnumerator<CESpawnedMobComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var mob, out var xform))
        {
            if (_mobState.IsDead(uid) || HasComp<ActorComponent>(uid) || xform.MapUid is not { } map)
                continue;

            if (PlayerTooClose(players, map, _transform.GetWorldPosition(xform), station.DespawnDistance))
                mob.LastPlayerNearby = _timing.CurTime;
            else if (_timing.CurTime - mob.LastPlayerNearby >= station.DespawnDelay)
                QueueDel(uid);
        }
    }

    private void UpdateDirector(Entity<CEStationMobSpawnComponent> station)
    {
        var waiting = GetStationPlayers(station);
        if (waiting.Count == 0)
            return;

        var mobs = GetAliveMobs();
        var serverFree = _cfg.GetCVar(CCVars.CEMobSpawnServerLimit) - mobs.Count;

        while (waiting.Count > 0)
        {
            var cluster = TakeCluster(waiting, station.Comp.ClusterRadius);
            var extra = cluster.Count - 1;
            var limit = station.Comp.ClusterLimit + station.Comp.LimitPerExtraPlayer * extra;
            var free = Math.Min(limit - CountMobsAround(station.Comp, cluster, mobs), serverFree);

            // No saving up while there is no room for mobs.
            if (free <= 0)
                continue;

            var pool = Earn(station.Comp, cluster, limit);
            var chance = station.Comp.UpdateInterval / station.Comp.SpendInterval;
            if (_random.NextFloat() >= chance)
                continue;

            var spent = Spend(station, cluster, pool, free, out var spawned);
            serverFree -= spawned;
            Pay(cluster, pool, spent);
        }
    }

    /// <summary>
    /// Adds this update's income to the cluster and returns its whole pool.
    /// </summary>
    private float Earn(CEStationMobSpawnComponent station, List<DirectorPlayer> cluster, int limit)
    {
        var income = station.BudgetPerSecond *
                     (float) station.UpdateInterval.TotalSeconds *
                     (1f + station.ExtraPlayerBudget * (cluster.Count - 1));

        if (!_dayCycle.IsDayNow(cluster[0].Map))
            income *= station.NightMultiplier;

        var pool = 0f;
        foreach (var player in cluster)
        {
            pool += player.Budget.Budget;
        }

        pool = Math.Min(pool + income, limit);
        foreach (var player in cluster)
        {
            player.Budget.Budget = pool / cluster.Count;
        }

        return pool;
    }

    /// <summary>
    /// Buys packs with a random part of the pool. Returns the budget spent.
    /// </summary>
    private float Spend(
        Entity<CEStationMobSpawnComponent> station,
        List<DirectorPlayer> cluster,
        float pool,
        int free,
        out int spawned)
    {
        spawned = 0;
        var nowhere = false;
        var money = pool * _random.NextFloat(station.Comp.MinSpendShare, 1f);
        var spent = 0f;

        var weights = new Dictionary<CEMobSpawnPrototype, float>();
        foreach (var id in station.Comp.Spawns)
        {
            var spawn = _proto.Index(id);
            weights[spawn] = spawn.Weight;
        }

        while (weights.Count > 0 && free > spawned)
        {
            var spawn = _random.Pick(weights);
            var affordable = (int) ((money - spent) / spawn.Cost);
            var max = Math.Min(Math.Min(spawn.MaxPack, affordable), free - spawned);

            if (max < Math.Min(spawn.MinPack, free - spawned))
            {
                weights.Remove(spawn);
                continue;
            }

            var size = _random.Next(Math.Min(spawn.MinPack, max), max + 1);
            var center = cluster[_random.Next(cluster.Count)].Uid;
            var count = SpawnPack(station, spawn, Transform(center).Coordinates, size);

            // Nowhere to put these around the cluster: try something else.
            if (count == 0)
            {
                weights.Remove(spawn);
                nowhere = true;
                continue;
            }

            spawned += count;
            spent += count * spawn.Cost;
        }

        // No saving up where nothing can appear, e.g. deep in the city.
        return spawned == 0 && nowhere ? money : spent;
    }

    private void Pay(List<DirectorPlayer> cluster, float pool, float spent)
    {
        foreach (var player in cluster)
        {
            player.Budget.Budget = (pool - spent) / cluster.Count;
        }
    }

    /// <summary>
    /// Living players on the station's levels, suppressed or not: suppressors only keep mobs from appearing inside.
    /// </summary>
    private List<DirectorPlayer> GetStationPlayers(Entity<CEStationMobSpawnComponent> station)
    {
        var result = new List<DirectorPlayer>();
        foreach (var (uid, map, position) in GetPlayers())
        {
            if (TryGetStation(uid, out var own) && own.Owner == station.Owner)
                result.Add(new DirectorPlayer(uid, map, position, EnsureComp<CEMobSpawnBudgetComponent>(uid)));
        }

        return result;
    }

    /// <summary>
    /// Removes and returns one group of players standing close to each other on one level, directly or through others.
    /// </summary>
    private static List<DirectorPlayer> TakeCluster(List<DirectorPlayer> players, float radius)
    {
        var cluster = new List<DirectorPlayer> { players[^1] };
        players.RemoveAt(players.Count - 1);

        for (var i = 0; i < cluster.Count; i++)
        {
            var member = cluster[i];
            for (var j = players.Count - 1; j >= 0; j--)
            {
                var other = players[j];
                if (other.Map != member.Map ||
                    Vector2.DistanceSquared(other.Position, member.Position) > radius * radius)
                    continue;

                cluster.Add(other);
                players.RemoveAt(j);
            }
        }

        return cluster;
    }

    private List<(EntityUid Map, Vector2 Position)> GetAliveMobs()
    {
        var mobs = new List<(EntityUid Map, Vector2 Position)>();
        var query = EntityQueryEnumerator<CESpawnedMobComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (_mobState.IsDead(uid) || xform.MapUid is not { } map)
                continue;

            mobs.Add((map, _transform.GetWorldPosition(xform)));
        }

        return mobs;
    }

    private int CountMobsAround(
        CEStationMobSpawnComponent station,
        List<DirectorPlayer> cluster,
        List<(EntityUid Map, Vector2 Position)> mobs)
    {
        var count = 0;
        var radiusSquared = station.CountRadius * station.CountRadius;
        foreach (var (map, position) in mobs)
        {
            foreach (var player in cluster)
            {
                if (player.Map != map || Vector2.DistanceSquared(player.Position, position) > radiusSquared)
                    continue;

                count++;
                break;
            }
        }

        return count;
    }

    private readonly record struct DirectorPlayer(
        EntityUid Uid,
        EntityUid Map,
        Vector2 Position,
        CEMobSpawnBudgetComponent Budget);
}
