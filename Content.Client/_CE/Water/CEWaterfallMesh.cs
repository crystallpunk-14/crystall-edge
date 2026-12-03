using System.Numerics;
using Content.Shared._CE.Water;
using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared._CE.ZLevels.Core.EntitySystems;
using Robust.Client.Graphics;
using Robust.Shared.Map.Components;

namespace Content.Client._CE.Water;

/// <summary>
/// Quads of the waterfalls on a grid, drawn with water_fall.swsl on the level the water falls into.
/// A waterfall is a thin sheet of falling water as tall as a wall (<see cref="CESharedZLevelsSystem.ZLevelOffset"/>),
/// as wide as the tile and <see cref="SheetThickness"/> thick, standing against one side of its tile: the side where
/// the water comes over the edge of the floor above (<see cref="ChooseSide"/>), so over the face of the cliff or wall
/// under that edge. The side is fixed in the world and doesn't turn with the camera.
/// The sheet is seen like a wall block: its face towards the camera from the water it lands in up to the ceiling, then
/// its top. Against the back of the tile as the camera sees it, that is a wide sheet; against a side, an edge-on strip;
/// against the front, it hides under the floor of the level above, all but its top, as it should.
/// Its top is what shows through the hole from the level above, where the floor covers the rest, so it is right from
/// both levels.
/// <see cref="CEWaterOverlay"/> draws the foam around the foot on the water, under entities;
/// <see cref="CEWaterfallOverlay"/> draws the sheet and the spray over walls and mobs.
/// Quads are built as if the camera looked from the south, then turned around the tile centre to face the camera.
/// </summary>
public sealed class CEWaterfallMesh
{
    // Kinds of quads for water_fall.swsl.
    private const int KindColumn = 0;
    private const int KindSplash = 2;
    private const int KindSpray = 3;

    // Sides of the tile as the camera sees them, for water_fall.swsl.
    private const int SideBack = 0;
    private const int SideRight = 1;
    private const int SideFront = 2;
    private const int SideLeft = 3;

    /// <summary>
    /// How thick the sheet of falling water is, in tiles; must match water_fall.swsl.
    /// </summary>
    private const float SheetThickness = 0.2f;

    private const float LevelHeight = CESharedZLevelsSystem.ZLevelOffset;

    /// <summary>
    /// Grid directions a sheet may stand at, in the order ties are settled.
    /// </summary>
    private static readonly Vector2i[] Directions =
    {
        new(0, 1),
        new(1, 0),
        new(0, -1),
        new(-1, 0),
    };

    private readonly CEClientWaterSystem _water;
    private readonly SharedMapSystem _map;
    private readonly CESharedZLevelsSystem _zLevels;
    private readonly EntityQuery<CEZLevelHighGroundComponent> _highGroundQuery;
    private readonly EntityQuery<CEZMapComponent> _zMapQuery;
    private readonly EntityQuery<MapGridComponent> _gridQuery;

    /// <summary>
    /// Waterfalls gathered by <see cref="Gather"/>, from the back of the screen to the front.
    /// </summary>
    public readonly List<Fall> Falls = new();

    /// <param name="Side">The side of the tile the sheet stands against, as the camera sees it: 0 back, 1 right,
    /// 2 front, 3 left.</param>
    /// <param name="Neighbours">Neighbours with water falling too, against the same side, as the camera sees them:
    /// 1 left, 2 right, 4 front, 8 back. A row of them makes one wide sheet.</param>
    /// <param name="Walls">Neighbours with a wall, bits as for <paramref name="Neighbours"/>.</param>
    /// <param name="BaseCode">0 if the water falls on through the tile, otherwise 1 + the water depth it lands in
    /// (1 on the surface of full water on the level below).
    /// </param>
    public readonly record struct Fall(
        Vector2i Tile,
        byte Level,
        int Side,
        int Neighbours,
        int Walls,
        int BaseCode,
        int Seed);

    public CEWaterfallMesh(IEntityManager entity)
    {
        _water = entity.System<CEClientWaterSystem>();
        _map = entity.System<SharedMapSystem>();
        _zLevels = entity.System<CESharedZLevelsSystem>();
        _highGroundQuery = entity.GetEntityQuery<CEZLevelHighGroundComponent>();
        _zMapQuery = entity.GetEntityQuery<CEZMapComponent>();
        _gridQuery = entity.GetEntityQuery<MapGridComponent>();
    }

    /// <summary>
    /// Gathers the waterfalls of the grid within the bounds into <see cref="Falls"/>.
    /// <paramref name="up"/> is the grid-local direction of the top of the screen.
    /// </summary>
    public void Gather(
        Entity<MapGridComponent> grid,
        Dictionary<Vector2i, CEWaterChunk> chunks,
        Box2 localBounds,
        Vector2i up)
    {
        Falls.Clear();
        if (!_water.HasFalls(grid))
            return;

        var right = new Vector2i(up.Y, -up.X);
        EntityUid? below = null;
        Entity<MapGridComponent>? above = null;
        if (_zMapQuery.TryComp(grid, out var zMap))
        {
            if (_zLevels.TryMapDown((grid, zMap), out var belowMap))
                below = belowMap.Owner;

            if (_zLevels.TryMapUp((grid, zMap), out var aboveMap) && _gridQuery.TryComp(aboveMap, out var aboveGrid))
                above = (aboveMap.Owner, aboveGrid);
        }

        var chunkWorldSize = (float) CEWaterChunk.Size * grid.Comp.TileSize;
        var startX = (int) MathF.Floor(localBounds.Left / chunkWorldSize);
        var startY = (int) MathF.Floor(localBounds.Bottom / chunkWorldSize);
        var endX = (int) MathF.Floor(localBounds.Right / chunkWorldSize);
        var endY = (int) MathF.Floor(localBounds.Top / chunkWorldSize);

        for (var chunkY = startY; chunkY <= endY; chunkY++)
        {
            for (var chunkX = startX; chunkX <= endX; chunkX++)
            {
                var chunkIndices = new Vector2i(chunkX, chunkY);
                if (!chunks.TryGetValue(chunkIndices, out var chunk) || chunk.Fall == null)
                    continue;

                for (var i = 0; i < CEWaterChunk.Size * CEWaterChunk.Size; i++)
                {
                    var level = chunk.Fall[i];
                    if (level == 0)
                        continue;

                    var tile = CEWaterChunk.GetTile(chunkIndices, i);
                    var direction = ChooseSide(above, tile);

                    var neighbours = 0;
                    var walls = 0;
                    Check(grid, above, tile - right, direction, 1, ref neighbours, ref walls);
                    Check(grid, above, tile + right, direction, 2, ref neighbours, ref walls);
                    Check(grid, above, tile - up, direction, 4, ref neighbours, ref walls);
                    Check(grid, above, tile + up, direction, 8, ref neighbours, ref walls);

                    // Water falling into an open tile over full water (a waterfall into a river) lands on its
                    // surface, which lies where this level's floor would be.
                    var baseCode = HasFloor(grid, tile) || LandsOnSurface(below, tile) ? chunk.Get(i) + 1 : 0;

                    // Varies the pattern from fall to fall; stable, so it doesn't jump between frames.
                    var seed = ((tile.X * 73856093) ^ (tile.Y * 19349663)) & 15;
                    Falls.Add(new Fall(tile, level, ToScreenSide(direction, up), neighbours, walls, baseCode, seed));
                }
            }
        }

        // Back to front, so a sheet nearer the camera is drawn over one behind it.
        Falls.Sort((a, b) => Depth(b.Tile, up).CompareTo(Depth(a.Tile, up)));
    }

    /// <summary>
    /// How far towards the top of the screen the tile is.
    /// </summary>
    private static int Depth(Vector2i tile, Vector2i up)
    {
        return tile.X * up.X + tile.Y * up.Y;
    }

    /// <summary>
    /// The grid direction of the side of the tile the sheet stands against: towards the floor of the level above the
    /// water comes from, the neighbour of the hole with the deepest water up there, or with a floor at all. Ties, and
    /// a hole with no floor around it, go by <see cref="Directions"/>, so the side doesn't depend on the camera.
    /// </summary>
    private Vector2i ChooseSide(Entity<MapGridComponent>? above, Vector2i tile)
    {
        if (above is not { } aboveGrid)
            return Directions[0];

        var best = Directions[0];
        var bestScore = -1;
        foreach (var direction in Directions)
        {
            var neighbour = tile + direction;
            if (!HasFloor(aboveGrid, neighbour))
                continue;

            int score = _water.GetDepth(aboveGrid, neighbour);
            if (score <= bestScore)
                continue;

            best = direction;
            bestScore = score;
        }

        return best;
    }

    private static int ToScreenSide(Vector2i direction, Vector2i up)
    {
        if (direction == up)
            return SideBack;

        if (direction == -up)
            return SideFront;

        return direction == new Vector2i(up.Y, -up.X) ? SideRight : SideLeft;
    }

    private void Check(
        Entity<MapGridComponent> grid,
        Entity<MapGridComponent>? above,
        Vector2i tile,
        Vector2i direction,
        int bit,
        ref int neighbours,
        ref int walls)
    {
        if (_water.GetFallLevel(grid, tile) > 0 && ChooseSide(above, tile) == direction)
            neighbours |= bit;

        if (HasWall(grid, tile))
            walls |= bit;
    }

    /// <summary>
    /// Foam and rings on the water around the foot of the fall.
    /// </summary>
    public void AddSplash(List<DrawVertexUV2DColor> vertices, in Fall fall, Angle angle)
    {
        if (fall.BaseCode == 0)
            return;

        var left = fall.Tile.X;
        var bottom = fall.Tile.Y + BaseHeight(fall);
        var box = new Box2(left - 0.5f, bottom - 0.5f, left + 1.5f, bottom + 1.5f);
        AddQuad(vertices, fall, KindSplash, box, angle, new Vector2(-1, -1), new Vector2(1, 1));
    }

    /// <summary>
    /// The sheet of falling water: its face towards the camera up to the ceiling, then its top.
    /// </summary>
    public void AddColumn(List<DrawVertexUV2DColor> vertices, in Fall fall, Angle angle, Vector2i up)
    {
        var footprint = Footprint(fall);
        var baseHeight = BaseHeight(fall);

        // Place across the screen of the tile's left edge, a whole number that runs on from tile to tile:
        // the falling pattern continues across a row of falls without a seam.
        var right = new Vector2(up.Y, -up.X);
        var along = Vector2.Dot(new Vector2(fall.Tile.X + 0.5f, fall.Tile.Y + 0.5f), right) - 0.5f;
        along += footprint.Left - fall.Tile.X;

        var from = footprint.Bottom + baseHeight;
        var to = footprint.Top + LevelHeight;

        // The top of a wall in front covers the floor of the tile up to the ceiling's height on the screen.
        if ((fall.Walls & 4) != 0)
            from = MathF.Max(from, fall.Tile.Y + LevelHeight);

        if (to <= from)
            return;

        // UV.y: height on the screen above the foot of the face on the floor.
        var box = new Box2(footprint.Left, from, footprint.Right, to);
        AddQuad(
            vertices,
            fall,
            KindColumn,
            box,
            angle,
            new Vector2(along, from - footprint.Bottom),
            new Vector2(along + footprint.Width, to - footprint.Bottom));
    }

    /// <summary>
    /// Drops and mist thrown up off the foot, away from the side the sheet stands at.
    /// </summary>
    public void AddSpray(List<DrawVertexUV2DColor> vertices, in Fall fall, Angle angle)
    {
        // Nothing to splash on.
        if (fall.BaseCode == 0)
            return;

        // UV: place on the screen from the front left corner of the tile on the water surface.
        var left = fall.Tile.X;
        var surface = fall.Tile.Y + BaseHeight(fall);
        var box = new Box2(left - 0.4f, surface - 0.4f, left + 1.4f, surface + 1.7f);
        AddQuad(vertices, fall, KindSpray, box, angle, new Vector2(-0.4f, -0.4f), new Vector2(1.4f, 1.7f));
    }

    /// <summary>
    /// Where the sheet stands on the floor, as if the camera looked from the south.
    /// </summary>
    private static Box2 Footprint(in Fall fall)
    {
        var left = fall.Tile.X;
        var bottom = fall.Tile.Y;
        return fall.Side switch
        {
            SideRight => new Box2(left + 1 - SheetThickness, bottom, left + 1, bottom + 1),
            SideFront => new Box2(left, bottom, left + 1, bottom + SheetThickness),
            SideLeft => new Box2(left, bottom, left + SheetThickness, bottom + 1),
            _ => new Box2(left, bottom + 1 - SheetThickness, left + 1, bottom + 1),
        };
    }

    private static float BaseHeight(in Fall fall)
    {
        return fall.BaseCode > 0
            ? (fall.BaseCode - 1) / (float) CEWaterChunk.MaxDepth * LevelHeight
            : 0f;
    }

    /// <summary>
    /// Queues a quad: UV is the position on the quad (what it means depends on the kind, see water_fall.swsl),
    /// UV2 the fall's data: kind * 16 + strength level, and
    /// neighbours + 16 * walls + 256 * base code + 4096 * seed + 65536 * side.
    /// </summary>
    private static void AddQuad(
        List<DrawVertexUV2DColor> vertices,
        in Fall fall,
        int kind,
        Box2 box,
        Angle angle,
        Vector2 uvFrom,
        Vector2 uvTo)
    {
        var center = new Vector2(fall.Tile.X + 0.5f, fall.Tile.Y + 0.5f);
        var data = new Vector2(
            kind * 16 + fall.Level,
            fall.Neighbours + 16 * fall.Walls + 256 * fall.BaseCode + 4096 * fall.Seed + 65536 * fall.Side);

        new Box2Rotated(box, angle, center).GetCorners(out var bl, out var br, out var tr, out var tl);

        vertices.Add(Vertex(bl, uvFrom, data));
        vertices.Add(Vertex(br, new Vector2(uvTo.X, uvFrom.Y), data));
        vertices.Add(Vertex(tr, uvTo, data));
        vertices.Add(Vertex(bl, uvFrom, data));
        vertices.Add(Vertex(tr, uvTo, data));
        vertices.Add(Vertex(tl, new Vector2(uvFrom.X, uvTo.Y), data));
    }

    private static DrawVertexUV2DColor Vertex(Vector2 position, Vector2 uv, Vector2 data)
    {
        return new DrawVertexUV2DColor { Position = position, UV = uv, UV2 = data, Color = Color.White };
    }

    private bool LandsOnSurface(EntityUid? below, Vector2i tile)
    {
        return below is { } belowGrid && _water.GetDepth(belowGrid, tile) == CEWaterChunk.MaxDepth;
    }

    private bool HasFloor(Entity<MapGridComponent> grid, Vector2i tile)
    {
        return _map.TryGetTileRef(grid, grid.Comp, tile, out var tileRef) && !tileRef.Tile.IsEmpty;
    }

    private bool HasWall(Entity<MapGridComponent> grid, Vector2i tile)
    {
        var anchored = _map.GetAnchoredEntitiesEnumerator(grid, grid.Comp, tile);
        while (anchored.MoveNext(out var uid))
        {
            if (_highGroundQuery.HasComp(uid))
                return true;
        }

        return false;
    }
}
