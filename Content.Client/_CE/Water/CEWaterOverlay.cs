using System.Numerics;
using System.Runtime.InteropServices;
using Content.Client.Viewport;
using Content.Shared._CE.Water;
using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared._CE.ZLevels.Core.EntitySystems;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.Client._CE.Water;

/// <summary>
/// Draws water as a block, the way walls look: depth d of 7 raises the surface by d/7 of a wall's height
/// (<see cref="CESharedZLevelsSystem.ZLevelOffset"/>) and shows a side face towards the camera wherever the water in
/// front is lower. The water is shaped as a smooth blend of its tiles, rounded off along dry ground, so its edges
/// don't follow the grid; blocks are drawn from the back of the view to the front, so nearer water covers the sides
/// of the water behind it. Everything is drawn under entities with water_surface.swsl (refraction of the floor, waves,
/// caustics, glints, shore foam, wet ground around and rings from <see cref="CEWaterRippleSystem"/>); mobs and items in
/// the water are sunk by <see cref="CEWaterlineSystem"/>.
/// Of a waterfall (<see cref="CEWaterfallMesh"/>) only the foam around its foot is drawn here, on the water under
/// entities, so walls cover it; <see cref="CEWaterfallOverlay"/> draws the column itself.
/// Runs in every z-level render pass, each pass drawing only the grids of its own map.
/// Camera rotation is assumed to snap to 90 degrees.
/// </summary>
public sealed partial class CEWaterOverlay : Overlay
{
    [Dependency] private IEntityManager _entity = default!;
    [Dependency] private IPrototypeManager _prototype = default!;

    private static readonly ProtoId<ShaderPrototype> SurfaceShader = "CEWaterSurface";
    private static readonly ProtoId<ShaderPrototype> OpenSurfaceShader = "CEWaterOpenSurface";
    private static readonly ProtoId<ShaderPrototype> FallShader = "CEWaterFall";

    private static readonly Color ShallowColor = Color.FromHex("#5fb4d9");
    private static readonly Color DeepColor = Color.FromHex("#14456f");

    /// <summary>
    /// Added to the neighbour mask of a water block drawn on a dry tile: the rounded edge of the water beside it.
    /// </summary>
    private const int DryTileCode = 256;

    // Kinds of quads for water_open_surface.swsl, in the first UV channel.
    private const byte LakeSurface = 0;
    private const byte SeaSurface = 1;
    private const byte LakeShore = 2;
    private const byte SeaShore = 3;

    /// <summary>
    /// Quads sent to the GPU in one draw at most; the engine's batch holds 65532 vertices.
    /// </summary>
    private const int MaxQuadsPerDraw = 8192;

    /// <summary>
    /// East, west, north, south, then the corners north-east, north-west, south-east, south-west: the order of the
    /// bits in the neighbour masks the water shaders read. Corners let foam round the corners of the shore.
    /// </summary>
    private static readonly Vector2i[] Sides =
    [
        new(1, 0), new(-1, 0), new(0, 1), new(0, -1),
        new(1, 1), new(-1, 1), new(1, -1), new(-1, -1),
    ];

    private static readonly int[] OppositeSide = [1, 0, 3, 2, 7, 6, 5, 4];

    /// <summary>
    /// Neighbours as the camera sees them, as (steps to the right of the screen, steps up it): right, left, back,
    /// front, back-right, back-left, front-right, front-left. The bit order of <see cref="GetShoreMask"/>.
    /// A plain array: the sandbox rejects the inline arrays the compiler makes of a collection expression in a Span.
    /// </summary>
    private static readonly (int Across, int Along)[] ViewSides =
    [
        (1, 0), (-1, 0), (0, 1), (0, -1),
        (1, 1), (-1, 1), (1, -1), (-1, -1),
    ];

    /// <summary>
    /// Land tiles next to the water surfaces being drawn, gathered while drawing them.
    /// </summary>
    private readonly Dictionary<Vector2i, ShoreTile> _shoreTiles = new();

    private record struct ShoreTile(int WaterSides, bool Sea);

    /// <summary>
    /// Currents at the four corners of a tile (see <see cref="GetCornerFlow"/>), blended across the tile's quads.
    /// </summary>
    private readonly record struct TileFlow(
        Vector2 Origin,
        Vector2 BottomLeft,
        Vector2 BottomRight,
        Vector2 TopLeft,
        Vector2 TopRight)
    {
        public static readonly TileFlow Still = default;

        /// <summary>
        /// The current at a grid-local position, blended from the corners; positions off the tile take its edge.
        /// </summary>
        public Vector2 At(Vector2 position)
        {
            return Blend(Vector2.Clamp(position - Origin, Vector2.Zero, Vector2.One));
        }

        /// <summary>
        /// Like <see cref="At"/>, but carried on in a straight line off the tile: the quad of a water block reaches
        /// below its surface, and the current must still come out right on the surface after interpolation.
        /// </summary>
        public Vector2 Extended(Vector2 position)
        {
            return Blend(position - Origin);
        }

        private Vector2 Blend(Vector2 local)
        {
            var bottom = Vector2.Lerp(BottomLeft, BottomRight, local.X);
            var top = Vector2.Lerp(TopLeft, TopRight, local.X);
            return Vector2.Lerp(bottom, top, local.Y);
        }
    }

    /// <summary>
    /// Vertices of the quads queued for the current shader, drawn at once by <see cref="FlushQuads"/>.
    /// </summary>
    private readonly List<DrawVertexUV2DColor> _vertices = new();

    /// <summary>
    /// Corner currents of the water grid being drawn: each corner is shared by four tiles.
    /// </summary>
    private readonly Dictionary<Vector2i, Vector2> _cornerFlows = new();

    /// <summary>
    /// Tiles drawn as water blocks: those with water, and the dry ones beside them its rounded edges reach into.
    /// </summary>
    private readonly List<(Vector2i Tile, byte Depth, bool Dry)> _blocks = new();

    /// <summary>
    /// Dry tiles beside drawn water, with the depth of the deepest water next to them.
    /// </summary>
    private readonly Dictionary<Vector2i, byte> _dryEdges = new();

    private readonly CEClientWaterSystem _water;
    private readonly CEWaterRippleSystem _ripples;
    private readonly CEWaterSurfaceSystem _surfaces;
    private readonly CESharedZLevelsSystem _zLevels;
    private readonly EntityQuery<CEZMapComponent> _zMapQuery;
    private readonly SharedMapSystem _map;
    private readonly SharedTransformSystem _transform;
    private readonly EntityQuery<CEZLevelHighGroundComponent> _highGroundQuery;

    /// <summary>
    /// One shader instance per grid: draws are queued and read the parameters when flushed, so grids drawn in the
    /// same pass can't share one.
    /// </summary>
    private readonly Dictionary<EntityUid, ShaderInstance> _shaders = new();

    /// <summary>
    /// Shader instances for the water surfaces lying on each grid, for the same reason.
    /// </summary>
    private readonly Dictionary<EntityUid, ShaderInstance> _openSurfaceShaders = new();

    /// <summary>
    /// Shader instances for the waterfalls on each grid.
    /// </summary>
    private readonly Dictionary<EntityUid, ShaderInstance> _fallShaders = new();

    private readonly CEWaterfallMesh _fallMesh;

    private readonly Vector2[] _ripplePositions = new Vector2[CEWaterRippleSystem.MaxRipples];
    private readonly float[] _rippleAges = new float[CEWaterRippleSystem.MaxRipples];
    private readonly float[] _rippleStrengths = new float[CEWaterRippleSystem.MaxRipples];

    private List<Entity<MapGridComponent>> _grids = new();

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowEntities;

    public override bool RequestScreenTexture => true;

    public CEWaterOverlay()
    {
        IoCManager.InjectDependencies(this);

        _water = _entity.System<CEClientWaterSystem>();
        _ripples = _entity.System<CEWaterRippleSystem>();
        _surfaces = _entity.System<CEWaterSurfaceSystem>();
        _zLevels = _entity.System<CESharedZLevelsSystem>();
        _zMapQuery = _entity.GetEntityQuery<CEZMapComponent>();
        _map = _entity.System<SharedMapSystem>();
        _transform = _entity.System<SharedTransformSystem>();
        _highGroundQuery = _entity.GetEntityQuery<CEZLevelHighGroundComponent>();
        _fallMesh = new CEWaterfallMesh(_entity);
    }

    protected override void DisposeBehavior()
    {
        base.DisposeBehavior();

        foreach (var shader in _shaders.Values)
        {
            shader.Dispose();
        }

        foreach (var shader in _openSurfaceShaders.Values)
        {
            shader.Dispose();
        }

        foreach (var shader in _fallShaders.Values)
        {
            shader.Dispose();
        }

        _shaders.Clear();
        _openSurfaceShaders.Clear();
        _fallShaders.Clear();
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        return args.MapId != MapId.Nullspace && args.Viewport.Eye != null;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (ScreenTexture == null)
            return;

        var handle = args.WorldHandle;
        var screenUp = (-args.Viewport.Eye!.Rotation).RotateVec(new Vector2(0, 1));

        _grids.Clear();
        _map.FindGridsIntersecting(args.MapId, args.WorldAABB, ref _grids, approx: true, includeMap: true);

        foreach (var grid in _grids)
        {
            var chunks = _water.GetChunks(grid);
            var surfaces = _surfaces.GetSurfaces(grid);
            if (chunks is not { Count: > 0 } && surfaces is not { Count: > 0 })
                continue;

            var (_, worldRot, worldMatrix, invMatrix) = _transform.GetWorldPositionRotationMatrixWithInv(grid.Owner);
            handle.SetTransform(worldMatrix);

            // Enlarged by a tile: raised surfaces of tiles just below the view reach into it.
            var localBounds = invMatrix.TransformBox(args.WorldBounds).Enlarged(1);

            var up = SnapToCardinal((-worldRot).RotateVec(screenUp));

            if (chunks is { Count: > 0 })
            {
                handle.UseShader(PrepareShader(args, grid, invMatrix, up));
                var covering = GetCoveringGrid(args, grid);
                DrawWater(handle, grid, covering, GetGridBelow(grid), chunks, localBounds, up, GetAngle(up));
                FlushQuads(handle);
            }

            // The surface of full water on the level below lies flat on this level's floor.
            if (surfaces is { Count: > 0 })
            {
                handle.UseShader(PrepareOpenSurfaceShader(args, grid, invMatrix));
                DrawSurfaces(handle, grid, surfaces, localBounds);
                FlushQuads(handle);
            }

            // Over the surfaces: a fall into the full water below this level lands on its surface.
            if (chunks is { Count: > 0 } && _water.HasFalls(grid))
            {
                handle.UseShader(PrepareFallShader(grid));
                DrawFallFeet(handle, grid, chunks, localBounds, up, GetAngle(up));
                FlushQuads(handle);
            }
        }

        handle.UseShader(null);
        handle.SetTransform(Matrix3x2.Identity);

        PruneShaders();
    }

    private void DrawWater(
        DrawingHandleWorld handle,
        Entity<MapGridComponent> grid,
        Entity<MapGridComponent>? coveringGrid,
        EntityUid? below,
        Dictionary<Vector2i, CEWaterChunk> chunks,
        Box2 localBounds,
        Vector2i up,
        Angle angle)
    {
        _cornerFlows.Clear();
        _blocks.Clear();
        _dryEdges.Clear();
        GetChunkRange(grid, localBounds, out var start, out var end);
        for (var chunkY = start.Y; chunkY <= end.Y; chunkY++)
        {
            for (var chunkX = start.X; chunkX <= end.X; chunkX++)
            {
                var chunkIndices = new Vector2i(chunkX, chunkY);
                if (!chunks.TryGetValue(chunkIndices, out var chunk))
                    continue;

                for (var i = 0; i < CEWaterChunk.Size * CEWaterChunk.Size; i++)
                {
                    var depth = chunk.Get(i);
                    if (depth == 0)
                        continue;

                    var tile = CEWaterChunk.GetTile(chunkIndices, i);

                    // Seen from above, full water open to the level above is covered by what that level draws:
                    // the surface, or more water. Drawing it here too would show a second layer under it.
                    if (depth == CEWaterChunk.MaxDepth && coveringGrid is { } covering && !HasFloor(covering, tile))
                        continue;

                    // Water pouring through a hole is the top of the waterfall the level below draws there,
                    // not a block of water hanging over the hole.
                    if (below is { } belowGrid && _water.GetFallLevel(belowGrid, tile) > 0 && !HasFloor(grid, tile))
                        continue;

                    _blocks.Add((tile, depth, false));

                    // The rounded edge of the water reaches into the corners of the dry ground beside it.
                    foreach (var side in Sides)
                    {
                        var next = tile + side;
                        if (_water.GetDepth(grid, next) != 0 || HasHighGround(grid, next) || !HasFloor(grid, next))
                            continue;

                        _dryEdges[next] = Math.Max(_dryEdges.GetValueOrDefault(next), depth);
                    }
                }
            }
        }

        foreach (var (tile, depth) in _dryEdges)
        {
            _blocks.Add((tile, depth, true));
        }

        // From the back of the view to the front: nearer water covers the sides of the water behind it, as it would.
        _blocks.Sort((a, b) => (b.Tile.X * up.X + b.Tile.Y * up.Y).CompareTo(a.Tile.X * up.X + a.Tile.Y * up.Y));

        foreach (var (tile, depth, dry) in _blocks)
        {
            DrawBlock(handle, grid, tile, depth, dry, up, angle);
        }
    }

    private EntityUid? GetGridBelow(EntityUid grid)
    {
        if (_zMapQuery.TryComp(grid, out var zMap) && _zLevels.TryMapDown((grid, zMap), out var below))
            return below.Owner;

        return null;
    }

    /// <summary>
    /// Foam and rings on the water around the foot of every waterfall.
    /// </summary>
    private void DrawFallFeet(
        DrawingHandleWorld handle,
        Entity<MapGridComponent> grid,
        Dictionary<Vector2i, CEWaterChunk> chunks,
        Box2 localBounds,
        Vector2i up,
        Angle angle)
    {
        _fallMesh.Gather(grid, chunks, localBounds, up);
        foreach (var fall in _fallMesh.Falls)
        {
            _fallMesh.AddSplash(_vertices, fall, angle);

            if (_vertices.Count >= MaxQuadsPerDraw * 6)
                FlushQuads(handle);
        }
    }

    private ShaderInstance PrepareFallShader(EntityUid grid)
    {
        if (!_fallShaders.TryGetValue(grid, out var shader))
        {
            shader = _prototype.Index(FallShader).InstanceUnique();
            _fallShaders[grid] = shader;
        }

        return shader;
    }

    private void DrawSurfaces(
        DrawingHandleWorld handle,
        Entity<MapGridComponent> grid,
        Dictionary<Vector2i, CEWaterSurfaceChunk> surfaces,
        Box2 localBounds)
    {
        // Surfaces show the water of the level below, and flow with its currents.
        EntityUid? below = null;
        if (_zMapQuery.TryComp(grid, out var zMap) && _zLevels.TryMapDown((grid, zMap), out var belowMap))
            below = belowMap.Owner;

        _cornerFlows.Clear();

        GetChunkRange(grid, localBounds, out var start, out var end);
        for (var chunkY = start.Y; chunkY <= end.Y; chunkY++)
        {
            for (var chunkX = start.X; chunkX <= end.X; chunkX++)
            {
                var chunkIndices = new Vector2i(chunkX, chunkY);
                if (!surfaces.TryGetValue(chunkIndices, out var chunk) || chunk.Surface == 0)
                    continue;

                for (var i = 0; i < CEWaterChunk.Size * CEWaterChunk.Size; i++)
                {
                    var bit = 1UL << i;
                    if ((chunk.Surface & bit) == 0)
                        continue;

                    var tile = CEWaterChunk.GetTile(chunkIndices, i);
                    var sea = (chunk.Sea & bit) != 0;
                    var box = Box2.FromDimensions(tile, Vector2.One);
                    var landSides = GetLandSides(grid, tile, sea);
                    var flow = below is { } belowGrid ? GetTileFlow(belowGrid, tile, Vector2.Zero) : TileFlow.Still;
                    DrawQuad(handle, new Box2Rotated(box), sea ? SeaSurface : LakeSurface, landSides, flow);
                }
            }
        }

        // The land next to the water gets the foam washing up on it.
        foreach (var (tile, shore) in _shoreTiles)
        {
            if (!HasFloor(grid, tile) || HasHighGround(grid, tile))
                continue;

            var box = Box2.FromDimensions(tile, Vector2.One);
            DrawQuad(handle, new Box2Rotated(box), shore.Sea ? SeaShore : LakeShore, shore.WaterSides, TileFlow.Still);
        }

        _shoreTiles.Clear();
    }

    /// <summary>
    /// Sides of a surface tile with no water surface next to them (1 east, 2 west, 4 north, 8 south): the shore.
    /// Those neighbours are remembered as shore tiles, with the side the water is on.
    /// </summary>
    private float GetLandSides(EntityUid grid, Vector2i tile, bool sea)
    {
        var mask = 0;
        for (var i = 0; i < Sides.Length; i++)
        {
            var neighbour = tile + Sides[i];
            if (_surfaces.TryGetSurface(grid, neighbour, out _))
                continue;

            mask |= 1 << i;

            // Seen from the land, the water lies the opposite way.
            var shore = _shoreTiles.GetValueOrDefault(neighbour);
            shore.WaterSides |= 1 << OppositeSide[i];
            shore.Sea |= sea;
            _shoreTiles[neighbour] = shore;
        }

        return mask;
    }

    private bool HasHighGround(Entity<MapGridComponent> grid, Vector2i tile)
    {
        var anchored = _map.GetAnchoredEntitiesEnumerator(grid, grid.Comp, tile);
        while (anchored.MoveNext(out var uid))
        {
            if (_highGroundQuery.HasComp(uid))
                return true;
        }

        return false;
    }

    /// <summary>
    /// The level above the grid, when this pass draws a level below the viewer's own: everything this level shows
    /// through an opening is seen from above. Null on the viewer's own level, where the water around it must show.
    /// </summary>
    private Entity<MapGridComponent>? GetCoveringGrid(in OverlayDrawArgs args, Entity<MapGridComponent> grid)
    {
        if (args.Viewport.Eye is not ScalingViewport.ZEye { Depth: < 0 }
            || !_zMapQuery.TryComp(grid, out var zMap)
            || !_zLevels.TryMapUp((grid, zMap), out var above)
            || !_entity.TryGetComponent<MapGridComponent>(above, out var aboveGrid))
            return null;

        return (above, aboveGrid);
    }

    private bool HasFloor(Entity<MapGridComponent> grid, Vector2i tile)
    {
        return _map.TryGetTileRef(grid, grid.Comp, tile, out var tileRef) && !tileRef.Tile.IsEmpty;
    }

    private static void GetChunkRange(
        Entity<MapGridComponent> grid,
        Box2 localBounds,
        out Vector2i start,
        out Vector2i end)
    {
        var chunkWorldSize = (float) CEWaterChunk.Size * grid.Comp.TileSize;
        start = new Vector2i(
            (int) MathF.Floor(localBounds.Left / chunkWorldSize),
            (int) MathF.Floor(localBounds.Bottom / chunkWorldSize));
        end = new Vector2i(
            (int) MathF.Floor(localBounds.Right / chunkWorldSize),
            (int) MathF.Floor(localBounds.Top / chunkWorldSize));
    }

    private readonly List<EntityUid> _deadGrids = new();

    /// <summary>
    /// Drops shader instances of grids that no longer exist.
    /// </summary>
    private void PruneShaders()
    {
        PruneShaders(_shaders);
        PruneShaders(_openSurfaceShaders);
        PruneShaders(_fallShaders);
    }

    private void PruneShaders(Dictionary<EntityUid, ShaderInstance> shaders)
    {
        _deadGrids.Clear();
        foreach (var gridUid in shaders.Keys)
        {
            if (!_entity.EntityExists(gridUid))
                _deadGrids.Add(gridUid);
        }

        foreach (var gridUid in _deadGrids)
        {
            shaders.Remove(gridUid, out var shader);
            shader?.Dispose();
        }
    }

    private ShaderInstance PrepareOpenSurfaceShader(
        in OverlayDrawArgs args,
        Entity<MapGridComponent> grid,
        Matrix3x2 invMatrix)
    {
        if (!_openSurfaceShaders.TryGetValue(grid, out var shader))
        {
            shader = _prototype.Index(OpenSurfaceShader).InstanceUnique();
            _openSurfaceShaders[grid] = shader;
        }

        SetScreenMapping(shader, args, invMatrix);
        var count = _ripples.GetRipples(grid, _ripplePositions, _rippleAges, _rippleStrengths);

        shader.SetParameter("SCREEN_TEXTURE", ScreenTexture!);

        shader.SetParameter("rippleCount", count);
        shader.SetParameter("ripplePosition", _ripplePositions);
        shader.SetParameter("rippleAge", _rippleAges);
        shader.SetParameter("rippleStrength", _rippleStrengths);
        return shader;
    }

    /// <summary>
    /// Screen corners on the grid: the shaders turn screen positions into grid positions with them.
    /// FRAGCOORD starts at the bottom left, viewport-local space at the top left.
    /// </summary>
    private static void SetScreenMapping(ShaderInstance shader, in OverlayDrawArgs args, Matrix3x2 invMatrix)
    {
        var size = (Vector2) args.Viewport.Size;
        var bottomLeft = Vector2.Transform(args.Viewport.LocalToWorld(new Vector2(0, size.Y)).Position, invMatrix);
        var bottomRight = Vector2.Transform(args.Viewport.LocalToWorld(size).Position, invMatrix);
        var topLeft = Vector2.Transform(args.Viewport.LocalToWorld(Vector2.Zero).Position, invMatrix);

        shader.SetParameter("worldOrigin", bottomLeft);
        shader.SetParameter("worldAxisX", bottomRight - bottomLeft);
        shader.SetParameter("worldAxisY", topLeft - bottomLeft);
    }

    private ShaderInstance PrepareShader(
        in OverlayDrawArgs args,
        Entity<MapGridComponent> grid,
        Matrix3x2 invMatrix,
        Vector2i up)
    {
        if (!_shaders.TryGetValue(grid, out var shader))
        {
            shader = _prototype.Index(SurfaceShader).InstanceUnique();
            _shaders[grid] = shader;
        }

        SetScreenMapping(shader, args, invMatrix);

        var count = _ripples.GetRipples(grid, _ripplePositions, _rippleAges, _rippleStrengths);

        shader.SetParameter("SCREEN_TEXTURE", ScreenTexture!);
        shader.SetParameter("viewUp", (Vector2) up);
        shader.SetParameter("shallowColor", new Vector3(ShallowColor.R, ShallowColor.G, ShallowColor.B));
        shader.SetParameter("deepColor", new Vector3(DeepColor.R, DeepColor.G, DeepColor.B));
        shader.SetParameter("rippleCount", count);
        shader.SetParameter("ripplePosition", _ripplePositions);
        shader.SetParameter("rippleAge", _rippleAges);
        shader.SetParameter("rippleStrength", _rippleStrengths);
        return shader;
    }

    /// <summary>
    /// One quad covering a tile's block of water: its surface, raised by the water's height, and the side below it.
    /// water_surface.swsl shapes the water within it, rounding it off along the dry ground around (see
    /// <see cref="GetShoreMask"/>), so the quad of a dry tile beside the water draws the rounded edge that reaches
    /// into it, and nothing else.
    /// </summary>
    private void DrawBlock(
        DrawingHandleWorld handle,
        Entity<MapGridComponent> grid,
        Vector2i tile,
        byte depth,
        bool dry,
        Vector2i up,
        Angle angle)
    {
        var height = GetHeight(depth);

        // The surface is shifted towards the top of the screen: its currents come from the tile under it.
        var flow = GetTileFlow(grid, tile, (Vector2) up * height);
        var code = GetShoreMask(grid, tile, up) + (dry ? DryTileCode : 0);

        // Built as if the camera looked from the south, then turned around the tile centre to face the camera.
        var box = new Box2(tile.X, tile.Y, tile.X + 1, tile.Y + 1 + height);
        var quad = new Box2Rotated(box, angle, new Vector2(tile.X + 0.5f, tile.Y + 0.5f));
        quad.GetCorners(out var bottomLeft, out var bottomRight, out var topRight, out var topLeft);

        // UV: depth * 2 + across the quad (0..1), code * 4 + up the quad (0..1 + height). The whole parts stay the
        // same over the quad, the fractions run across it. UV2: the current at each corner.
        var top = 1 + height;
        var bl = BlockVertex(bottomLeft, depth, 0f, code, 0f, flow);
        var br = BlockVertex(bottomRight, depth, 1f, code, 0f, flow);
        var tr = BlockVertex(topRight, depth, 1f, code, top, flow);
        var tl = BlockVertex(topLeft, depth, 0f, code, top, flow);

        _vertices.Add(bl);
        _vertices.Add(br);
        _vertices.Add(tr);
        _vertices.Add(bl);
        _vertices.Add(tr);
        _vertices.Add(tl);

        if (_vertices.Count >= MaxQuadsPerDraw * 6)
            FlushQuads(handle);
    }

    private static DrawVertexUV2DColor BlockVertex(
        Vector2 position,
        byte depth,
        float across,
        int code,
        float along,
        in TileFlow flow)
    {
        return new DrawVertexUV2DColor
        {
            Position = position,
            UV = new Vector2(depth * 2 + across, code * 4 + along),
            UV2 = flow.Extended(position),
            Color = Color.White,
        };
    }

    /// <summary>
    /// Queues a quad drawn with the 1x1 white texture: UV carries the tile's data instead of texture coordinates (the
    /// same at every corner), UV2 the current at each corner.
    /// </summary>
    private void DrawQuad(DrawingHandleWorld handle, Box2Rotated quad, float first, float data, in TileFlow flow)
    {
        quad.GetCorners(out var bottomLeft, out var bottomRight, out var topRight, out var topLeft);
        var uv = new Vector2(first, data);

        var bl = new DrawVertexUV2DColor { Position = bottomLeft, UV = uv, UV2 = flow.At(bottomLeft), Color = Color.White };
        var br = new DrawVertexUV2DColor { Position = bottomRight, UV = uv, UV2 = flow.At(bottomRight), Color = Color.White };
        var tr = new DrawVertexUV2DColor { Position = topRight, UV = uv, UV2 = flow.At(topRight), Color = Color.White };
        var tl = new DrawVertexUV2DColor { Position = topLeft, UV = uv, UV2 = flow.At(topLeft), Color = Color.White };

        _vertices.Add(bl);
        _vertices.Add(br);
        _vertices.Add(tr);
        _vertices.Add(bl);
        _vertices.Add(tr);
        _vertices.Add(tl);

        if (_vertices.Count >= MaxQuadsPerDraw * 6)
            FlushQuads(handle);
    }

    /// <summary>
    /// Draws the queued quads with the current shader in one go.
    /// </summary>
    private void FlushQuads(DrawingHandleWorld handle)
    {
        if (_vertices.Count == 0)
            return;

        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList, Texture.White, CollectionsMarshal.AsSpan(_vertices));
        _vertices.Clear();
    }

    /// <summary>
    /// Corner currents of a tile of water on the grid; <paramref name="offset"/> is how far its quads are shifted.
    /// </summary>
    private TileFlow GetTileFlow(EntityUid grid, Vector2i tile, Vector2 offset)
    {
        return new TileFlow(
            tile + offset,
            GetCornerFlow(grid, tile),
            GetCornerFlow(grid, tile + new Vector2i(1, 0)),
            GetCornerFlow(grid, tile + new Vector2i(0, 1)),
            GetCornerFlow(grid, tile + new Vector2i(1, 1)));
    }

    /// <summary>
    /// The current at a tile corner: the average over the tiles around it that hold water. Neighbouring tiles share
    /// their corners, so the current changes smoothly across the water instead of jumping at every tile edge.
    /// </summary>
    private Vector2 GetCornerFlow(EntityUid grid, Vector2i corner)
    {
        if (_cornerFlows.TryGetValue(corner, out var cached))
            return cached;

        var sum = Vector2.Zero;
        var count = 0;
        for (var x = -1; x <= 0; x++)
        {
            for (var y = -1; y <= 0; y++)
            {
                var tile = corner + new Vector2i(x, y);
                if (_water.GetDepth(grid, tile) == 0)
                    continue;

                count++;
                if (_water.TryGetCurrent(grid, tile, out var current, out _))
                    sum += current;
            }
        }

        var flow = count > 0 ? sum / count : Vector2.Zero;
        _cornerFlows[corner] = flow;
        return flow;
    }

    /// <summary>
    /// The dry ground around a tile, as the camera sees it: bits for right, left, back, front, then back-right,
    /// back-left, front-right, front-left (back is the top of the screen). Water rounds off and foams along it.
    /// Walls don't count: they cover the edge of the water anyway, and it would only draw back from them.
    /// </summary>
    private int GetShoreMask(Entity<MapGridComponent> grid, Vector2i tile, Vector2i up)
    {
        var right = new Vector2i(up.Y, -up.X);

        var mask = 0;
        for (var i = 0; i < ViewSides.Length; i++)
        {
            var (across, along) = ViewSides[i];
            var next = tile + right * across + up * along;
            if (_water.GetDepth(grid, next) == 0 && !HasHighGround(grid, next))
                mask |= 1 << i;
        }

        return mask;
    }

    private static float GetHeight(byte depth)
    {
        return depth / (float) CEWaterChunk.MaxDepth * CESharedZLevelsSystem.ZLevelOffset;
    }

    internal static Vector2i SnapToCardinal(Vector2 vec)
    {
        if (MathF.Abs(vec.X) > MathF.Abs(vec.Y))
            return new Vector2i(MathF.Sign(vec.X), 0);

        return new Vector2i(0, vec.Y >= 0 ? 1 : -1);
    }

    /// <summary>
    /// Rotation turning local up (+Y) into the given direction.
    /// </summary>
    internal static Angle GetAngle(Vector2i up)
    {
        return up switch
        {
            (1, 0) => Angle.FromDegrees(-90),
            (0, -1) => Angle.FromDegrees(180),
            (-1, 0) => Angle.FromDegrees(90),
            _ => Angle.Zero,
        };
    }
}
