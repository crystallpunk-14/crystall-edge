using System.Diagnostics;
using System.Linq;
using Content.Server._CE.Procedural.Environs.Buffer;
using Content.Server._CE.Procedural.Environs.Components;
using Content.Server._CE.Procedural.Environs.Steps;
using Content.Server._CE.Procedural.Generation.Points;
using Content.Server._CE.ZLevels.Core;
using Content.Server._CE.ZLevels.Core.Components;
using Content.Server.Decals;
using Content.Server.Parallax;
using Content.Server.Station.Events;
using Content.Server.Station.Systems;
using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared.CCVar;
using Content.Shared.Decals;
using Content.Shared.Maps;
using Content.Shared.Tag;
using Robust.Server.GameObjects;
using Robust.Shared.Configuration;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._CE.Procedural.Environs;

/// <summary>
/// Generates the environs around a station's drawn city: reads the city into a buffer, runs the map's and its
/// modifiers' steps phase by phase, then puts the result into the world once.
/// </summary>
public sealed partial class CEEnvironsSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IComponentFactory _compFactory = default!;
    [Dependency] private ITileDefinitionManager _tileDefs = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private MapSystem _map = default!;
    [Dependency] private BiomeSystem _biome = default!;
    [Dependency] private DecalSystem _decals = default!;
    [Dependency] private TileSystem _tile = default!;
    [Dependency] private CEDungeonSystem _dungeon = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private TagSystem _tags = default!;

    [SubscribeLocalEvent(after: [typeof(CEZLevelsSystem)])]
    private void OnStationPostInit(Entity<CEStationEnvironsComponent> ent, ref StationPostInitEvent args)
    {
        if (!_cfg.GetCVar(CCVars.CEWildlandsEnabled))
        {
            Log.Info($"Environs generation disabled by {CCVars.CEWildlandsEnabled.Name}, skipping {ToPrettyString(ent)}.");
            return;
        }

        var environs = _proto.Index(ent.Comp.Environs);
        var maps = GetLevels(ent);
        if (maps.Count == 0)
        {
            Log.Error($"Station {ToPrettyString(ent)} has no grid maps to generate environs around.");
            return;
        }

        var seed = _cfg.GetCVar(CCVars.CEWildlandsSeed);
        if (seed == 0)
            seed = _random.Next();

        var stopwatch = Stopwatch.StartNew();

        var buffer = CreateBuffer(environs, maps);
        var mapPoints = CEProceduralPoint.Resolve(environs.Points, environs.Center, seed, new List<Vector2i>());
        var taken = new List<Vector2i>();
        foreach (var positions in mapPoints.Values)
        {
            taken.AddRange(positions);
        }

        var steps = Assemble(environs, buffer, seed, mapPoints, taken);
        foreach (var (step, context) in steps)
        {
            try
            {
                step.Run(context);
            }
            catch (Exception e)
            {
                Log.Error($"Environs step {step.GetType().Name} of {environs.ID} failed: {e}");
            }
        }

        var generated = stopwatch.Elapsed.TotalSeconds;
        var spawned = Commit(buffer);

        Log.Info($"Generated environs {environs.ID} for {ToPrettyString(ent)} with seed {seed}: " +
                 $"{steps.Count} steps in {generated:0.00}s, {spawned} entities placed in {stopwatch.Elapsed.TotalSeconds - generated:0.00}s.");
    }

    /// <summary>
    /// Steps of the map, its modifiers and its city modifiers sorted by phase, each with its own context and seed,
    /// so switching one modifier off doesn't reshuffle the others.
    /// </summary>
    private List<(CEEnvironsStep Step, CEEnvironsContext Context)> Assemble(
        CEEnvironsMapPrototype environs,
        CEEnvironsBuffer buffer,
        int seed,
        Dictionary<string, List<Vector2i>> mapPoints,
        List<Vector2i> taken)
    {
        var entries = new List<(CEEnvironsStep Step, CEEnvironsContext Context, int Part, int Index)>();
        var baseContext = new CEEnvironsContext(
            buffer,
            EntityManager,
            _proto,
            _tileDefs,
            _tile,
            _biome,
            _dungeon,
            seed,
            environs.Center,
            false,
            mapPoints);

        AddPart(entries, environs.Steps, baseContext, 0);

        var part = 1;
        foreach (var (list, city) in new[] { (environs.Modifiers, false), (environs.CityModifiers, true) })
        {
            foreach (var id in list)
            {
                var modifier = _proto.Index(id);
                var partSeed = unchecked(seed + part * 7919);
                var points = mapPoints;
                if (modifier.Points.Count > 0)
                {
                    points = new Dictionary<string, List<Vector2i>>(mapPoints);
                    var own = CEProceduralPoint.Resolve(modifier.Points, environs.Center, partSeed, taken, tile =>
                    {
                        var i = buffer.Index(tile);
                        return i >= 0 && buffer.City[i] == city;
                    });

                    foreach (var (pointId, positions) in own)
                    {
                        points[pointId] = positions;
                    }
                }

                AddPart(entries, modifier.Steps, baseContext with { Seed = partSeed, City = city, Points = points }, part);
                part++;
            }
        }

        return entries
            .OrderBy(e => e.Step.GetPhase())
            .ThenBy(e => e.Part)
            .ThenBy(e => e.Index)
            .Select(e => (e.Step, e.Context))
            .ToList();
    }

    private static void AddPart(
        List<(CEEnvironsStep Step, CEEnvironsContext Context, int Part, int Index)> entries,
        List<CEEnvironsStep> steps,
        CEEnvironsContext context,
        int part)
    {
        for (var n = 0; n < steps.Count; n++)
        {
            entries.Add((steps[n], context with { Seed = unchecked(context.Seed + n * 104729) }, part, n));
        }
    }

    private Dictionary<int, EntityUid> GetLevels(EntityUid station)
    {
        var levels = new Dictionary<int, EntityUid>();

        if (TryComp<CEStationZLevelsComponent>(station, out var stationZLevels) &&
            TryComp<CEZMapNetworkComponent>(stationZLevels.ZNetworkEntity, out var network))
        {
            foreach (var (depth, mapUid) in network.ZLevels)
            {
                if (mapUid is { } uid && HasComp<MapGridComponent>(uid))
                    levels[depth] = uid;
            }

            return levels;
        }

        // Single-level stations never get a z-network.
        if (_station.GetLargestGrid(station) is { } grid &&
            Transform(grid).MapUid is { } mainMap &&
            HasComp<MapGridComponent>(mainMap))
        {
            levels[0] = mainMap;
        }

        return levels;
    }

    /// <summary>
    /// A buffer covering the generated area and the whole city, with the drawn city already in it.
    /// </summary>
    private CEEnvironsBuffer CreateBuffer(CEEnvironsMapPrototype environs, Dictionary<int, EntityUid> maps)
    {
        var min = environs.Center - environs.Size / 2;
        var max = min + environs.Size;
        foreach (var map in maps.Values)
        {
            var tiles = _map.GetAllTilesEnumerator(map, Comp<MapGridComponent>(map));
            while (tiles.MoveNext(out var tileRef))
            {
                min = Vector2i.ComponentMin(min, tileRef.Value.GridIndices);
                max = Vector2i.ComponentMax(max, tileRef.Value.GridIndices + Vector2i.One);
            }
        }

        // One cell of margin lets the city fill walk all the way around the city.
        var buffer = new CEEnvironsBuffer(new Box2i(min - Vector2i.One, max + Vector2i.One), _proto, _compFactory, _tags);
        foreach (var (z, map) in maps)
        {
            StampCity(buffer.AddLevel(z, map));
        }

        FillCity(buffer);
        foreach (var level in buffer.Levels.Values)
        {
            for (var i = 0; i < buffer.Count; i++)
            {
                if (level.InCity(i))
                    level.Zones[i] = CEEnvironsZone.City;
            }
        }

        return buffer;
    }

    private void StampCity(CEEnvironsLevel level)
    {
        var grid = Comp<MapGridComponent>(level.Map);
        var tiles = _map.GetAllTilesEnumerator(level.Map, grid);
        while (tiles.MoveNext(out var tileRef))
        {
            var indices = tileRef.Value.GridIndices;
            var i = level.Buffer.Index(indices);
            level.Tiles[i] = tileRef.Value.Tile;
            level.OriginalTiles[i] = tileRef.Value.Tile;
            level.Buffer.City[i] = true;
            level.Mapped = true;

            var anchored = _map.GetAnchoredEntitiesEnumerator(level.Map, grid, indices);
            while (anchored.MoveNext(out var uid))
            {
                if (MetaData(uid.Value).EntityPrototype?.ID is not { } proto)
                    continue;

                level.AddExtra(i, new CEEnvironsEntity(proto, Transform(uid.Value).LocalRotation, uid.Value));
            }
        }
    }

    /// <summary>
    /// Empty pockets fully enclosed by the city belong to it.
    /// </summary>
    private static void FillCity(CEEnvironsBuffer buffer)
    {
        var outside = new bool[buffer.Count];
        var queue = new Queue<int>();
        outside[0] = true;
        queue.Enqueue(0);

        var neighbours = new List<int>();
        while (queue.TryDequeue(out var i))
        {
            buffer.GetNeighbours(i, neighbours);
            foreach (var n in neighbours)
            {
                if (outside[n] || buffer.City[n])
                    continue;

                outside[n] = true;
                queue.Enqueue(n);
            }
        }

        for (var i = 0; i < buffer.Count; i++)
        {
            if (!outside[i])
                buffer.City[i] = true;
        }
    }

    /// <summary>
    /// Writes the finished buffer into the world: changed tiles, then entities, then decals. Returns entities spawned.
    /// </summary>
    private int Commit(CEEnvironsBuffer buffer)
    {
        var spawned = 0;
        var tiles = new List<(Vector2i, Tile)>();

        foreach (var level in buffer.Levels.Values)
        {
            var map = level.Map;
            var grid = Comp<MapGridComponent>(map);

            foreach (var uid in level.Removed)
            {
                Del(uid);
            }

            foreach (var extras in level.Extras.Values)
            {
                foreach (var extra in extras)
                {
                    if (extra.Existing is not { } uid || extra.Proto == extra.OriginalProto || Deleted(uid))
                        continue;

                    var xform = Transform(uid);
                    var coords = xform.Coordinates;
                    var rotation = xform.LocalRotation;
                    Del(uid);
                    SpawnAttachedTo(extra.Proto, coords, rotation: rotation);
                    spawned++;
                }
            }

            tiles.Clear();
            for (var i = 0; i < buffer.Count; i++)
            {
                if (level.Tiles[i] != level.OriginalTiles[i])
                    tiles.Add((buffer.Position(i), level.Tiles[i]));
            }

            _map.SetTiles(map, grid, tiles);

            for (var i = 0; i < buffer.Count; i++)
            {
                if (level.Entities[i] is not { } proto || level.Tiles[i].IsEmpty)
                    continue;

                Spawn(proto, _map.GridTileToLocal(map, grid, buffer.Position(i)));
                spawned++;
            }

            foreach (var (i, extras) in level.Extras)
            {
                foreach (var extra in extras)
                {
                    if (extra.Existing is not null)
                        continue;

                    SpawnExtra(level, grid, i, extra);
                    spawned++;
                }
            }

            if (level.Decals.Count == 0)
                continue;

            EnsureComp<DecalGridComponent>(map);
            foreach (var decals in level.Decals.Values)
            {
                foreach (var decal in decals)
                {
                    _decals.TryAddDecal(
                        decal.Id,
                        new EntityCoordinates(map, decal.Position),
                        out _,
                        decal.Color,
                        decal.Angle,
                        decal.ZIndex,
                        decal.Cleanable);
                }
            }
        }

        return spawned;
    }

    private void SpawnExtra(CEEnvironsLevel level, MapGridComponent grid, int i, CEEnvironsEntity extra)
    {
        var coords = extra.Position is { } position
            ? new EntityCoordinates(level.Map, position)
            : _map.GridTileToLocal(level.Map, grid, level.Buffer.Position(i));

        var uid = SpawnAttachedTo(extra.Proto, coords, rotation: extra.Rotation);
        if (extra.Anchored is not { } anchored)
            return;

        var xform = Transform(uid);
        if (anchored && !xform.Anchored)
            _transform.AnchorEntity((uid, xform), (level.Map, grid));
        else if (!anchored && xform.Anchored)
            _transform.Unanchor(uid, xform);
    }
}
