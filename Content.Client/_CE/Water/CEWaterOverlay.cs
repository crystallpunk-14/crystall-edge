using System.Numerics;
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
/// front is lower. Everything is drawn under entities with water_surface.swsl (refraction of the floor, waves,
/// caustics, glints, shore foam and rings from <see cref="CEWaterRippleSystem"/>); mobs and items in the water are
/// sunk by <see cref="CEWaterlineSystem"/>.
/// Runs in every z-level render pass, each pass drawing only the grids of its own map.
/// Camera rotation is assumed to snap to 90 degrees.
/// </summary>
public sealed partial class CEWaterOverlay : Overlay
{
    [Dependency] private IEntityManager _entity = default!;
    [Dependency] private IPrototypeManager _prototype = default!;

    private static readonly ProtoId<ShaderPrototype> SurfaceShader = "CEWaterSurface";
    private static readonly ProtoId<ShaderPrototype> OpenSurfaceShader = "CEWaterOpenSurface";

    private static readonly Color ShallowColor = Color.FromHex("#5fb4d9");
    private static readonly Color DeepColor = Color.FromHex("#14456f");

    /// <summary>
    /// Value of the second UV channel marking a side face quad; surface quads carry their dry-side mask (0..15) there.
    /// </summary>
    private const float FaceMarker = 256f;

    // Kinds of quads for water_open_surface.swsl, in the first UV channel.
    private const byte LakeSurface = 0;
    private const byte SeaSurface = 1;
    private const byte LakeShore = 2;
    private const byte SeaShore = 3;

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
    /// Land tiles next to the water surfaces being drawn, gathered while drawing them.
    /// </summary>
    private readonly Dictionary<Vector2i, ShoreTile> _shoreTiles = new();

    private record struct ShoreTile(int WaterSides, bool Sea);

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

        _shaders.Clear();
        _openSurfaceShaders.Clear();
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

            if (chunks is { Count: > 0 })
            {
                var up = SnapToCardinal((-worldRot).RotateVec(screenUp));
                handle.UseShader(PrepareShader(args, grid, invMatrix, up));
                DrawWater(handle, grid, GetCoveringGrid(args, grid), chunks, localBounds, up, GetAngle(up));
            }

            // The surface of full water on the level below lies flat on this level's floor.
            if (surfaces is { Count: > 0 })
            {
                handle.UseShader(PrepareOpenSurfaceShader(args, grid, invMatrix));
                DrawSurfaces(handle, grid, surfaces, localBounds);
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
        Dictionary<Vector2i, CEWaterChunk> chunks,
        Box2 localBounds,
        Vector2i up,
        Angle angle)
    {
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

                    DrawTile(handle, grid, tile, depth, up, angle);
                }
            }
        }
    }

    private void DrawSurfaces(
        DrawingHandleWorld handle,
        Entity<MapGridComponent> grid,
        Dictionary<Vector2i, CEWaterSurfaceChunk> surfaces,
        Box2 localBounds)
    {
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
                    DrawQuad(handle, new Box2Rotated(box), sea ? SeaSurface : LakeSurface, landSides);
                }
            }
        }

        // The land next to the water gets the foam washing up on it.
        foreach (var (tile, shore) in _shoreTiles)
        {
            if (!HasFloor(grid, tile) || HasHighGround(grid, tile))
                continue;

            var box = Box2.FromDimensions(tile, Vector2.One);
            DrawQuad(handle, new Box2Rotated(box), shore.Sea ? SeaShore : LakeShore, shore.WaterSides);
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

    private void DrawTile(
        DrawingHandleWorld handle,
        Entity<MapGridComponent> grid,
        Vector2i tile,
        byte depth,
        Vector2i up,
        Angle angle)
    {
        var height = GetHeight(depth);
        var frontHeight = GetFrontHeight(grid, tile - up);

        // Built as if the camera looked from the south, then turned around the tile centre to face the camera.
        var left = tile.X;
        var bottom = tile.Y;
        var center = new Vector2(left + 0.5f, bottom + 0.5f);

        // Side face, from what the tile in front covers up to the surface edge.
        if (height > frontHeight)
        {
            var faceBox = new Box2(left, bottom + frontHeight, left + 1, bottom + height);
            DrawQuad(handle, new Box2Rotated(faceBox, angle, center), depth, FaceMarker);
        }

        // Surface, raised by the water's height and cut where the tile in front covers it.
        var surfaceBox = new Box2(left, bottom + MathF.Max(height, frontHeight), left + 1, bottom + 1 + height);
        if (surfaceBox.Top > surfaceBox.Bottom)
            DrawQuad(handle, new Box2Rotated(surfaceBox, angle, center), depth, GetDryMask(grid, tile));
    }

    /// <summary>
    /// Draws a quad with the 1x1 white texture, using a zero-size region of it so the shader's UV carries the tile's
    /// data instead of texture coordinates. The texture's V axis is flipped when turned into UV.
    /// </summary>
    private static void DrawQuad(DrawingHandleWorld handle, Box2Rotated quad, byte depth, float data)
    {
        var region = new UIBox2(depth, 1 - data, depth, 1 - data);
        handle.DrawTextureRectRegion(Texture.White, quad, Color.White, region);
    }

    /// <summary>
    /// Neighbours with no water (bits as in <see cref="Sides"/>), where foam gathers.
    /// </summary>
    private float GetDryMask(Entity<MapGridComponent> grid, Vector2i tile)
    {
        var mask = 0;
        for (var i = 0; i < Sides.Length; i++)
        {
            if (_water.GetDepth(grid, tile + Sides[i]) == 0)
                mask |= 1 << i;
        }

        return mask;
    }

    /// <summary>
    /// How high the tile in front of a water tile rises: its own water, or a wall covering the whole height.
    /// </summary>
    private float GetFrontHeight(Entity<MapGridComponent> grid, Vector2i tile)
    {
        var anchored = _map.GetAnchoredEntitiesEnumerator(grid, grid.Comp, tile);
        while (anchored.MoveNext(out var uid))
        {
            if (_highGroundQuery.HasComp(uid))
                return CESharedZLevelsSystem.ZLevelOffset;
        }

        return GetHeight(_water.GetDepth(grid, tile));
    }

    private static float GetHeight(byte depth)
    {
        return depth / (float) CEWaterChunk.MaxDepth * CESharedZLevelsSystem.ZLevelOffset;
    }

    private static Vector2i SnapToCardinal(Vector2 vec)
    {
        if (MathF.Abs(vec.X) > MathF.Abs(vec.Y))
            return new Vector2i(MathF.Sign(vec.X), 0);

        return new Vector2i(0, vec.Y >= 0 ? 1 : -1);
    }

    /// <summary>
    /// Rotation turning local up (+Y) into the given direction.
    /// </summary>
    private static Angle GetAngle(Vector2i up)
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
