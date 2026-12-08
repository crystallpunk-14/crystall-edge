using Content.Shared._CE.Murk.Components;
using Content.Shared.CCVar;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._CE.Murk;

/// <summary>
/// Drains the color out of the local player's vision and creeps black veins over it the more
/// dissolved they are. Stepping into the murk hits with a blurred, colorless flare that slowly wears off.
/// </summary>
public sealed partial class CEMurkDissolvingOverlay : Overlay
{
    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IConfigurationManager _config = default!;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;
    public override bool RequestScreenTexture => true;

    private readonly ShaderInstance _shader;

    private static readonly ProtoId<ShaderPrototype> ShaderProto = "CEMurkVision";

    /// <summary>
    /// Dissolution level at which the effect reaches full strength.
    /// </summary>
    private const float FullStrengthAt = 0.8f;

    /// <summary>
    /// Strength added on top of the dissolution level at the peak of the entry flare.
    /// </summary>
    private const float FlareStrength = 0.65f;

    /// <summary>
    /// Radial blur at the peak of the flare. Skipped entirely with reduced motion.
    /// </summary>
    private const float FlareBlur = 0.13f;

    private const float FlareRiseSeconds = 0.3f;
    private const float FlareFallSeconds = 6f;

    /// <summary>
    /// How fast the shown level follows the real one, which only changes once a second.
    /// </summary>
    private const float SmoothingRate = 2f;

    private EntityUid? _viewer;
    private float _dissolved;
    private float _strength;
    private float _flare;
    private TimeSpan? _flareStart;

    public CEMurkDissolvingOverlay()
    {
        IoCManager.InjectDependencies(this);
        _shader = _prototypeManager.Index(ShaderProto).InstanceUnique();

        ZIndex = 9; // same as the noir overlay - over the damage/rainbow overlays, before the black and white shader
    }

    public void Flare()
    {
        // A flare that is still fading rises again from where it is instead of blinking off first.
        _flareStart = _timing.RealTime - TimeSpan.FromSeconds(GetFlare() * FlareRiseSeconds);
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        var viewer = _playerManager.LocalEntity;
        var dissolved = GetDissolved(viewer);

        // A new body starts from its own state: nothing to smooth from and no leftover flare.
        if (viewer != _viewer)
        {
            _viewer = viewer;
            _dissolved = dissolved;
            _flareStart = null;
        }

        _dissolved = MathHelper.Lerp(_dissolved, dissolved, 1f - MathF.Exp(-SmoothingRate * args.DeltaSeconds));
        _flare = GetFlare();
        _strength = Math.Clamp(_dissolved / FullStrengthAt + _flare * FlareStrength, 0f, 1f);
    }

    /// <summary>
    /// Envelope of the entry flare, 0 to 1.
    /// </summary>
    private float GetFlare()
    {
        if (_flareStart is not { } start)
            return 0f;

        var elapsed = (float) (_timing.RealTime - start).TotalSeconds;
        if (elapsed < FlareRiseSeconds)
            return elapsed / FlareRiseSeconds;

        var left = 1f - (elapsed - FlareRiseSeconds) / FlareFallSeconds;
        // Eased on both ends, so it lingers near the peak before letting go.
        if (left > 0f)
            return left * left * (3f - 2f * left);

        _flareStart = null;
        return 0f;
    }

    private float GetDissolved(EntityUid? viewer)
    {
        if (!_entityManager.TryGetComponent<CEMurkDissolvingStatusComponent>(viewer, out var status) || !status.OverlayEnabled)
            return 0f;

        return status.Dissolved;
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        if (!_entityManager.TryGetComponent(_playerManager.LocalEntity, out EyeComponent? eyeComp))
            return false;

        if (args.Viewport.Eye != eyeComp.Eye)
            return false;

        return _strength > 0.001f;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (ScreenTexture == null)
            return;

        var handle = args.WorldHandle;
        _shader.SetParameter("SCREEN_TEXTURE", ScreenTexture);
        _shader.SetParameter("Strength", _strength);
        _shader.SetParameter("Flare", _flare);
        _shader.SetParameter("Blur", _config.GetCVar(CCVars.ReducedMotion) ? 0f : _flare * FlareBlur);
        handle.UseShader(_shader);
        handle.DrawRect(args.WorldBounds, Color.White);
        handle.UseShader(null);
    }
}
