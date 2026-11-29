using System.Diagnostics;
using Content.Server._CE.Procedural.Generation;
using Content.Server._CE.Water;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Procedural.Wildlands.Effects;

/// <summary>
/// Floods the sea around the island with endless water. Every tile of the area (centred on the config's center) that
/// has no floor on <see cref="SurfaceDepth"/> is open sea: it gets a seabed on <see cref="SeabedDepth"/> and endless
/// full water sources on every level from the seabed up to the surface, so the sea's surface lies level with the
/// ground of the level above <see cref="SurfaceDepth"/>.
/// The sea is closed in on every water level so it doesn't drain away: <see cref="ShoreWall"/> on the island's open
/// tiles along the shore (caves stay dry until someone digs through), a ring of rock on the sea's side of tiles outside
/// the region (the city, which generation never touches; <see cref="EdgeWall"/> at the bottom holding up
/// <see cref="ShoreWall"/> above), and <see cref="EdgeWall"/> around the area.
/// The seabed belongs on the lowest z-level: tiles there never collapse, and walls standing on it hold up the edge
/// walls above.
/// </summary>
public sealed partial class Ocean : ICEWildlandsModifierEffect
{
    /// <summary>
    /// Size of the area filled with sea, centred on the config's center.
    /// </summary>
    [DataField(required: true)]
    public Vector2i Size;

    /// <summary>
    /// Z-level of the seabed.
    /// </summary>
    [DataField]
    public int SeabedDepth = -2;

    /// <summary>
    /// Highest z-level filled with water. Its water surface is level with the ground of the level above.
    /// </summary>
    [DataField]
    public int SurfaceDepth = -1;

    [DataField]
    public string SeabedTile = "CESand";

    /// <summary>
    /// Seals the island's open tiles that face the sea.
    /// </summary>
    [DataField]
    public EntProtoId ShoreWall = "CEWallStone";

    /// <summary>
    /// Rings the area, so the sea can't spill over its edge into the void.
    /// </summary>
    [DataField]
    public EntProtoId EdgeWall = "CEWallStoneIndestructable";

    private static readonly Vector2i[] Sides =
    [
        new(1, 0), new(-1, 0), new(0, 1), new(0, -1),
    ];

    public void Apply(CEProceduralGenerationContext context, IReadOnlyDictionary<int, EntityUid> levels)
    {
        var stopwatch = Stopwatch.StartNew();
        var entMan = context.EntityManager;
        var log = IoCManager.Resolve<ILogManager>().GetSawmill("ce.wildlands.ocean");

        if (!levels.TryGetValue(SurfaceDepth, out var surfaceMap) || !levels.TryGetValue(SeabedDepth, out _))
        {
            log.Error($"Ocean needs z-levels {SeabedDepth} and {SurfaceDepth}, the map doesn't have them.");
            return;
        }

        var waterLevels = new List<Entity<MapGridComponent>>();
        for (var depth = SeabedDepth; depth <= SurfaceDepth; depth++)
        {
            if (levels.TryGetValue(depth, out var map))
                waterLevels.Add((map, entMan.GetComponent<MapGridComponent>(map)));
        }

        var surfaceGrid = entMan.GetComponent<MapGridComponent>(surfaceMap);
        var min = context.Center - Size / 2;
        var max = min + Size - Vector2i.One;

        // Open sea: wherever the island has no floor on the surface level.
        var sea = new HashSet<Vector2i>();
        for (var x = min.X; x <= max.X; x++)
        {
            for (var y = min.Y; y <= max.Y; y++)
            {
                var tile = new Vector2i(x, y);
                if (context.Region.Contains(tile) && !HasFloor(context, (surfaceMap, surfaceGrid), tile))
                    sea.Add(tile);
            }
        }

        if (sea.Count == 0)
            return;

        var seabedTile = new Tile(context.TileDefManager[SeabedTile].TileId);
        var seabed = waterLevels[0];
        SetEmptyTiles(context, seabed, sea, seabedTile);

        // Tiles outside the region (the city) can't be touched, so the sea is walled off from them on its own side:
        // a ring of rock on every water level, the lowest one unbreakable to hold up the ones above it.
        var ring = new HashSet<Vector2i>();
        foreach (var tile in sea)
        {
            foreach (var side in Sides)
            {
                if (context.Region.Contains(tile + side))
                    continue;

                ring.Add(tile);
                break;
            }
        }

        foreach (var tile in ring)
        {
            for (var i = 0; i < waterLevels.Count; i++)
            {
                PlaceWall(context, waterLevels[i], tile, seabedTile, i == 0 ? EdgeWall : ShoreWall);
            }
        }

        sea.ExceptWith(ring);

        var water = entMan.System<CEWaterSystem>();
        foreach (var level in waterLevels)
        {
            SealShore(context, water, level, sea, min, max, seabedTile);
            SealEdge(context, level, min, max, seabedTile);
        }

        foreach (var level in waterLevels)
        {
            water.PlaceSources(level, sea, CEWaterSystem.MaxMass);
        }

        var seconds = stopwatch.Elapsed.TotalSeconds;
        log.Info($"Flooded {sea.Count} sea tiles on {waterLevels.Count} levels in {seconds:0.00}s.");
    }

    /// <summary>
    /// Island tiles next to the sea that water could get into get a shore wall.
    /// </summary>
    private void SealShore(
        CEProceduralGenerationContext context,
        CEWaterSystem water,
        Entity<MapGridComponent> level,
        HashSet<Vector2i> sea,
        Vector2i min,
        Vector2i max,
        Tile floor)
    {
        var shore = new HashSet<Vector2i>();
        foreach (var tile in sea)
        {
            foreach (var side in Sides)
            {
                var next = tile + side;
                if (sea.Contains(next)
                    || next.X < min.X || next.Y < min.Y || next.X > max.X || next.Y > max.Y
                    || !context.Region.Contains(next))
                    continue;

                shore.Add(next);
            }
        }

        foreach (var tile in shore)
        {
            if (HasFloor(context, level, tile) && water.IsBlocked(level, tile))
                continue;

            PlaceWall(context, level, tile, floor, ShoreWall);
        }
    }

    /// <summary>
    /// A ring of walls just outside the area.
    /// </summary>
    private void SealEdge(
        CEProceduralGenerationContext context,
        Entity<MapGridComponent> level,
        Vector2i min,
        Vector2i max,
        Tile floor)
    {
        for (var x = min.X - 1; x <= max.X + 1; x++)
        {
            PlaceWall(context, level, new Vector2i(x, min.Y - 1), floor, EdgeWall);
            PlaceWall(context, level, new Vector2i(x, max.Y + 1), floor, EdgeWall);
        }

        for (var y = min.Y; y <= max.Y; y++)
        {
            PlaceWall(context, level, new Vector2i(min.X - 1, y), floor, EdgeWall);
            PlaceWall(context, level, new Vector2i(max.X + 1, y), floor, EdgeWall);
        }
    }

    /// <summary>
    /// Replaces whatever is anchored on the tile with the wall, laying a floor first if there is none.
    /// </summary>
    private static void PlaceWall(
        CEProceduralGenerationContext context,
        Entity<MapGridComponent> level,
        Vector2i tile,
        Tile floor,
        EntProtoId wall)
    {
        if (!context.Region.Contains(tile))
            return;

        if (!HasFloor(context, level, tile))
            context.Map.SetTile(level, level.Comp, tile, floor);

        var toDelete = new List<EntityUid>();
        var anchored = context.Map.GetAnchoredEntitiesEnumerator(level, level.Comp, tile);
        while (anchored.MoveNext(out var uid))
        {
            toDelete.Add(uid.Value);
        }

        foreach (var uid in toDelete)
        {
            context.EntityManager.DeleteEntity(uid);
        }

        context.EntityManager.SpawnEntity(wall, context.Map.GridTileToLocal(level, level.Comp, tile));
    }

    private static void SetEmptyTiles(
        CEProceduralGenerationContext context,
        Entity<MapGridComponent> level,
        HashSet<Vector2i> tiles,
        Tile floor)
    {
        var changes = new List<(Vector2i, Tile)>();
        foreach (var tile in tiles)
        {
            if (!HasFloor(context, level, tile))
                changes.Add((tile, floor));
        }

        context.Map.SetTiles(level, level.Comp, changes);
    }

    private static bool HasFloor(CEProceduralGenerationContext context, Entity<MapGridComponent> level, Vector2i tile)
    {
        return context.Map.TryGetTileRef(level, level.Comp, tile, out var tileRef) && !tileRef.Tile.IsEmpty;
    }
}
