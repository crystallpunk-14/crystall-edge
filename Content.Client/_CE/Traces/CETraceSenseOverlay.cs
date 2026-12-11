using System.Numerics;
using Content.Client._CE.ZLevels.Core;
using Content.Client.Viewport;
using Content.Shared._CE.Traces;
using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared.CCVar;
using Content.Shared.Stealth.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Containers;
using Robust.Shared.Enums;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client._CE.Traces;

public sealed partial class CETraceSenseOverlay : Overlay
{
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private IGameTiming _timing = default!;

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowFOV;

    private static readonly ProtoId<ShaderPrototype> UnshadedProto = "unshaded";
    private static readonly ProtoId<ShaderPrototype> OutlineProto = "CETraceOutline";

    private static readonly Color DarknessColor = Color.Black;

    /// <summary>
    /// How dark the world gets at full strength.
    /// </summary>
    private const float Darkness = 0.85f;

    private const float FadeSeconds = 0.6f;
    private const float FlickerSpeed = 3.5f;

    /// <summary>
    /// How far the flicker pulls the marks' opacity down from full.
    /// </summary>
    private const float FlickerDepth = 0.45f;

    /// <summary>
    /// Half of the star width, in tiles.
    /// </summary>
    private const float StarSize = 0.2f;

    /// <summary>
    /// Thickness of the outline, in sprite pixels.
    /// </summary>
    private const float OutlineWidth = 2f;

    private static readonly Color MarkColor = Color.FromHsv(new Vector4(205f / 360f, 0.4f, 1f, 1f));

    private static readonly SpriteSpecifier StarSprite = new SpriteSpecifier.Rsi(new ResPath("/Textures/_CE/Effects/Traces/star.rsi"), "star");

    private readonly ShaderInstance _unshaded;
    private readonly Texture _starTexture;
    private readonly ShaderInstance _outlineShader;
    private readonly List<SpriteComponent.PostShaderEntry> _outlineEntry = new();
    private readonly SharedContainerSystem _container;
    private readonly SharedTransformSystem _transform;
    private readonly SpriteSystem _sprite;
    private readonly SharedMapSystem _map;

    private CEClientZLevelsSystem? _zLevels;

    private float _strength;
    private bool _flicker = true;

    // Reusable buffers, cleared every frame.
    private readonly HashSet<(EntityUid Grid, Vector2i Tile)> _tiles = new();
    private readonly HashSet<EntityUid> _targets = new();

    /// <summary>
    /// Whether the darkness is fading in (or fully shown), rather than fading out.
    /// </summary>
    public bool Active = true;

    public bool FadedOut => !Active && _strength <= 0f;

    public CETraceSenseOverlay()
    {
        IoCManager.InjectDependencies(this);

        _unshaded = _prototypeManager.Index(UnshadedProto).Instance();
        _outlineShader = _prototypeManager.Index(OutlineProto).InstanceUnique();
        _outlineEntry.Add(new SpriteComponent.PostShaderEntry("CETraceOutline", _outlineShader));
        _container = _entityManager.System<SharedContainerSystem>();
        _transform = _entityManager.System<SharedTransformSystem>();
        _sprite = _entityManager.System<SpriteSystem>();
        _starTexture = _sprite.Frame0(StarSprite);
        _map = _entityManager.System<SharedMapSystem>();

        _config.OnValueChanged(CCVars.ReducedMotion, OnReducedMotionChanged, invokeImmediately: true);
    }

    protected override void DisposeBehavior()
    {
        base.DisposeBehavior();

        _outlineShader.Dispose();

        _config.UnsubValueChanged(CCVars.ReducedMotion, OnReducedMotionChanged);
    }

    public void Fade()
    {
        Active = false;
    }

    private void OnReducedMotionChanged(bool reducedMotion)
    {
        _flicker = !reducedMotion;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        var step = args.DeltaSeconds / FadeSeconds;
        _strength = Math.Clamp(_strength + (Active ? step : -step), 0f, 1f);
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        // Several passes of one frame are drawn into the same buffer: only the top one gets the darkness.
        if (args.Viewport.Eye is ScalingViewport.ZEye zEye)
            return zEye.Depth > 0 && zEye.Depth == zEye.HighestDepth;

        if (_playerManager.LocalEntity is not { } player
            || !_entityManager.TryGetComponent(player, out EyeComponent? eyeComp)
            || args.Viewport.Eye != eyeComp.Eye)
            return false;

        // The player's own level is the last pass unless levels above it are rendered too.
        if (!_entityManager.TryGetComponent<CEZLevelViewerComponent>(player, out var viewer) || !viewer.LookUp)
            return true;

        _zLevels ??= _entityManager.System<CEClientZLevelsSystem>();
        return _zLevels.GetVisibleZLevelsAbove(player) == 0;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        handle.UseShader(_unshaded);

        handle.DrawRect(args.WorldBounds, DarknessColor.WithAlpha(Darkness * _strength));

        if (Active)
            DrawMarks(args);

        handle.SetTransform(Matrix3x2.Identity);
        handle.UseShader(null);
    }

    private void DrawMarks(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        var time = (float)_timing.RealTime.TotalSeconds;

        _tiles.Clear();
        _targets.Clear();

        var query = _entityManager.EntityQueryEnumerator<CETraceMarkerComponent, TransformComponent>();
        while (query.MoveNext(out _, out _, out var xform))
        {
            var parent = xform.ParentUid;

            if (_entityManager.TryGetComponent<MapGridComponent>(parent, out var grid))
            {
                if (xform.MapID != args.MapId)
                    continue;

                var tile = _map.CoordinatesToTile(parent, grid, xform.Coordinates);
                if (!_tiles.Add((parent, tile)))
                    continue;

                DrawStar(handle, parent, tile, grid.TileSize, time);
                continue;
            }

            if (_entityManager.HasComponent<MapComponent>(parent) || xform.MapID != args.MapId)
                continue;

            if (IsVisible(parent) && _targets.Add(parent))
                DrawOutline(args, parent, time);
        }
    }

    private void DrawStar(DrawingHandleWorld handle, EntityUid grid, Vector2i tile, ushort tileSize, float time)
    {
        handle.SetTransform(_transform.GetWorldMatrix(grid));

        var center = (new Vector2(tile.X, tile.Y) + new Vector2(0.5f)) * tileSize;
        var color = MarkColor.WithAlpha(GetFlicker(time));

        handle.DrawTextureRect(_starTexture, Box2.CenteredAround(center, new Vector2(StarSize * 2f)), color);
    }

    private void DrawOutline(in OverlayDrawArgs args, EntityUid thing, float time)
    {
        if (!_entityManager.TryGetComponent<SpriteComponent>(thing, out var sprite))
            return;

        var handle = args.WorldHandle;
        var (worldPos, worldRot) = _transform.GetWorldPositionRotation(thing);

        _outlineShader.SetParameter("outline_width", OutlineWidth);
        _outlineShader.SetParameter("outline_color", MarkColor.WithAlpha(GetFlicker(time)));

        // The sprite renders itself with the outline post-shader, so it goes through its own pass.
        handle.SetTransform(Matrix3x2.Identity);
        handle.UseShader(null);
        _sprite.RenderSprite((thing, sprite), handle, args.Viewport.Eye?.Rotation ?? Angle.Zero, worldRot, worldPos, _outlineEntry);
        handle.UseShader(_unshaded);
    }

    /// <summary>
    /// One flicker for every star and outline, so they pulse together.
    /// </summary>
    private float GetFlicker(float time)
    {
        return _flicker
            ? 1f - FlickerDepth + FlickerDepth * (0.5f + 0.5f * MathF.Sin(time * FlickerSpeed))
            : 1f - FlickerDepth * 0.5f;
    }

    /// <summary>
    /// Only things lying in plain view are marked. Anything in a container (a bag, a chest, a hand, a clothing slot)
    /// shows nothing, and neither does something hidden or in stealth.
    /// </summary>
    private bool IsVisible(EntityUid thing)
    {
        if (_container.IsEntityOrParentInContainer(thing))
            return false;

        if (!_entityManager.TryGetComponent<SpriteComponent>(thing, out var sprite) || !sprite.Visible)
            return false;

        return !_entityManager.TryGetComponent<StealthComponent>(thing, out var stealth) || !stealth.Enabled;
    }
}
