using System.Numerics;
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

    private static readonly Color ShallowColor = Color.FromHex("#5fb4d9");
    private static readonly Color DeepColor = Color.FromHex("#14456f");

    /// <summary>
    /// Value of the second UV channel marking a side face quad; surface quads carry their dry-side mask (0..15) there.
    /// </summary>
    private const float FaceMarker = 16f;

    private readonly CEClientWaterSystem _water;
    private readonly CEWaterRippleSystem _ripples;
    private readonly SharedMapSystem _map;
    private readonly SharedTransformSystem _transform;
    private readonly EntityQuery<CEZLevelHighGroundComponent> _highGroundQuery;

    /// <summary>
    /// One shader instance per grid: draws are queued and read the parameters when flushed, so grids drawn in the
    /// same pass can't share one.
    /// </summary>
    private readonly Dictionary<EntityUid, ShaderInstance> _shaders = new();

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

        _shaders.Clear();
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
            if (_water.GetChunks(grid) is not { Count: > 0 } chunks)
                continue;

            var (_, worldRot, worldMatrix, invMatrix) = _transform.GetWorldPositionRotationMatrixWithInv(grid.Owner);
            var up = SnapToCardinal((-worldRot).RotateVec(screenUp));
            var angle = GetAngle(up);

            handle.UseShader(PrepareShader(args, grid, invMatrix, up));
            handle.SetTransform(worldMatrix);

            // Enlarged by a tile: raised surfaces of tiles just below the view reach into it.
            var localBounds = invMatrix.TransformBox(args.WorldBounds).Enlarged(1);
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
                    if (!chunks.TryGetValue(chunkIndices, out var chunk))
                        continue;

                    for (var i = 0; i < CEWaterChunk.Size * CEWaterChunk.Size; i++)
                    {
                        var depth = chunk.Get(i);
                        if (depth == 0)
                            continue;

                        DrawTile(handle, grid, CEWaterChunk.GetTile(chunkIndices, i), depth, up, angle);
                    }
                }
            }
        }

        handle.UseShader(null);
        handle.SetTransform(Matrix3x2.Identity);

        PruneShaders();
    }

    private readonly List<EntityUid> _deadGrids = new();

    /// <summary>
    /// Drops shader instances of grids that no longer exist.
    /// </summary>
    private void PruneShaders()
    {
        _deadGrids.Clear();
        foreach (var gridUid in _shaders.Keys)
        {
            if (!_entity.EntityExists(gridUid))
                _deadGrids.Add(gridUid);
        }

        foreach (var gridUid in _deadGrids)
        {
            _shaders.Remove(gridUid, out var shader);
            shader?.Dispose();
        }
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

        // Screen corners on the grid: the shader turns screen positions into grid positions with them.
        // FRAGCOORD starts at the bottom left, viewport-local space at the top left.
        var size = (Vector2) args.Viewport.Size;
        var bottomLeft = Vector2.Transform(args.Viewport.LocalToWorld(new Vector2(0, size.Y)).Position, invMatrix);
        var bottomRight = Vector2.Transform(args.Viewport.LocalToWorld(size).Position, invMatrix);
        var topLeft = Vector2.Transform(args.Viewport.LocalToWorld(Vector2.Zero).Position, invMatrix);

        var count = _ripples.GetRipples(grid, _ripplePositions, _rippleAges, _rippleStrengths);

        shader.SetParameter("SCREEN_TEXTURE", ScreenTexture!);
        shader.SetParameter("worldOrigin", bottomLeft);
        shader.SetParameter("worldAxisX", bottomRight - bottomLeft);
        shader.SetParameter("worldAxisY", topLeft - bottomLeft);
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
    /// Sides of the tile with no water next to them (1 east, 2 west, 4 north, 8 south), where foam gathers.
    /// </summary>
    private float GetDryMask(Entity<MapGridComponent> grid, Vector2i tile)
    {
        var mask = 0;
        if (_water.GetDepth(grid, tile + new Vector2i(1, 0)) == 0)
            mask |= 1;
        if (_water.GetDepth(grid, tile + new Vector2i(-1, 0)) == 0)
            mask |= 2;
        if (_water.GetDepth(grid, tile + new Vector2i(0, 1)) == 0)
            mask |= 4;
        if (_water.GetDepth(grid, tile + new Vector2i(0, -1)) == 0)
            mask |= 8;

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
