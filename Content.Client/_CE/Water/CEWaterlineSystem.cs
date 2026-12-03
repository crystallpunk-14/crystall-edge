using System.Numerics;
using Content.Client.Graphics;
using Content.Shared._CE.Water;
using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared._CE.ZLevels.Core.EntitySystems;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._CE.Water;

/// <summary>
/// Client-only marker on mobs and items standing in water, which carry the waterline sprite post-shader.
/// </summary>
[RegisterComponent, Access(typeof(CEWaterlineSystem))]
public sealed partial class CEWaterlineComponent : Component
{
    [ViewVariables]
    public byte Depth;
}

/// <summary>
/// Sinks mobs and items standing in water: the part of the sprite under the water surface is tinted, see-through and
/// wobbling, with a bright line where the surface crosses it (water_waterline.swsl).
/// </summary>
public sealed partial class CEWaterlineSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private CEClientWaterSystem _water = default!;
    [Dependency] private CEWaterSurfaceSystem _surfaces = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    [Dependency] private EntityQuery<CEWaterlineComponent> _waterlineQuery = default!;
    [Dependency] private EntityQuery<MapGridComponent> _gridQuery = default!;
    [Dependency] private EntityQuery<SpriteComponent> _spriteQuery = default!;

    private static readonly ProtoId<ShaderPrototype> Shader = "CEWaterline";

    /// <summary>
    /// The engine renders post-shaded sprites into a target this much larger than the sprite (Clyde.PostShadeScale).
    /// </summary>
    private const float PostShadeScale = 1.25f;

    private static readonly Vector3 WaterTint = new(0.45f, 0.75f, 0.95f);

    /// <summary>
    /// How deep something floating on the surface of full water below looks sunk.
    /// </summary>
    private const byte SurfaceDepth = 4;

    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(0.1);
    private TimeSpan _nextCheck;

    private readonly HashSet<EntityUid> _inWater = new();
    private readonly List<EntityUid> _leftWater = new();

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_timing.RealTime < _nextCheck)
            return;

        _nextCheck = _timing.RealTime + CheckInterval;
        _inWater.Clear();

        var query = EntityQueryEnumerator<CEZPhysicsComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var zPhys, out var xform))
        {
            if (!zPhys.VelocityGravity
                || xform.Anchored
                || xform.GridUid is not { } gridUid
                || xform.ParentUid != gridUid
                || !HasWaterOrSurface(gridUid)
                || !_gridQuery.TryComp(gridUid, out var grid)
                || !_spriteQuery.HasComp(uid))
                continue;

            var tile = _map.TileIndicesFor(gridUid, grid, xform.Coordinates);
            var depth = _water.GetDepth(gridUid, tile);

            // Floating on the surface of full water below: sunk to about the waist.
            if (depth == 0 && _surfaces.TryGetSurface(gridUid, tile, out _))
                depth = SurfaceDepth;
            if (depth == 0)
                continue;

            _inWater.Add(uid);
            var waterline = EnsureComp<CEWaterlineComponent>(uid);
            waterline.Depth = depth;
            SetShader(uid, true);
        }

        _leftWater.Clear();
        var marked = EntityQueryEnumerator<CEWaterlineComponent>();
        while (marked.MoveNext(out var uid, out _))
        {
            if (!_inWater.Contains(uid))
                _leftWater.Add(uid);
        }

        foreach (var uid in _leftWater)
        {
            SetShader(uid, false);
            RemComp<CEWaterlineComponent>(uid);
        }
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<CEWaterlineComponent> ent, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(ent))
            SetShader(ent.Owner, false);
    }

    [SubscribeLocalEvent]
    private void OnBeforeShaderPost(Entity<CEWaterlineComponent> ent, ref BeforePostShaderRenderEvent args)
    {
        if (args.Id != ContentPostShaderIds.CEWaterline)
            return;

        args.Shader.SetParameter("waterline", GetWaterline((ent, args.Sprite), ent.Comp.Depth));
        args.Shader.SetParameter("waterTint", WaterTint);
    }

    /// <summary>
    /// Height of the water surface on the sprite's render target, 0 at its bottom and 1 at its top.
    /// The surface stands depth/7 of a z-level above the entity's position; the sprite's offset already includes how
    /// high the entity floats.
    /// </summary>
    private float GetWaterline(Entity<SpriteComponent> sprite, byte depth)
    {
        // A full tile of water covers the whole sprite.
        if (depth >= CEWaterChunk.MaxDepth)
            return 2f;

        var bounds = _sprite.GetLocalBounds(sprite);
        var center = sprite.Comp.Offset.Y + bounds.Center.Y;
        var height = MathF.Max(bounds.Height, 0.01f) * PostShadeScale;
        var surface = depth / (float) CEWaterChunk.MaxDepth * CESharedZLevelsSystem.ZLevelOffset;

        return 0.5f + (surface - center) / height;
    }

    /// <summary>
    /// The grid has water of its own or the surface of full water from the level below.
    /// </summary>
    private bool HasWaterOrSurface(EntityUid grid)
    {
        return _water.GetChunks(grid) is { Count: > 0 } || _surfaces.GetSurfaces(grid) is { Count: > 0 };
    }

    private void SetShader(Entity<SpriteComponent?> entity, bool enabled)
    {
        if (!Resolve(entity, ref entity.Comp, false))
            return;

        var hasShader = _sprite.TryGetPostShader(entity.Comp, ContentPostShaderIds.CEWaterline, out var existing);

        if (enabled)
        {
            if (hasShader)
                return;

            // Per-entity instance: sprite draws are queued and read params at flush time.
            var shader = ProtoMan.Index(Shader).InstanceUnique();
            var postShader = new SpriteComponent.PostShaderArgs(ContentPostShaderIds.CEWaterline, shader)
            {
                RaiseShaderEvent = true,
                After = ContentPostShaderIds.AfterBaseEffects,
            };
            _sprite.SetPostShader(entity.Comp, postShader);
        }
        else if (hasShader)
        {
            _sprite.RemovePostShader(entity.Comp, ContentPostShaderIds.CEWaterline);
            existing.Shader.Dispose();
        }
    }
}
