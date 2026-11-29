using Content.Shared._CE.Breath;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._CE.Water;

/// <summary>
/// Tints and wobbles the screen while the local mob's head is under water (<see cref="CEBreathComponent.Submerged"/>),
/// fading in and out.
/// </summary>
public sealed partial class CEUnderwaterOverlay : Overlay
{
    [Dependency] private IEntityManager _entity = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _prototype = default!;

    private static readonly ProtoId<ShaderPrototype> Shader = "CEUnderwater";

    /// <summary>
    /// Seconds to fade fully in or out.
    /// </summary>
    private const float FadeTime = 0.4f;

    private readonly ShaderInstance _shader;
    private float _strength;
    private TimeSpan _lastUpdate;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public override bool RequestScreenTexture => true;

    public CEUnderwaterOverlay()
    {
        IoCManager.InjectDependencies(this);
        _shader = _prototype.Index(Shader).InstanceUnique();
    }

    protected override void DisposeBehavior()
    {
        base.DisposeBehavior();
        _shader.Dispose();
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        if (args.Viewport.Eye == null)
            return false;

        // Only the pass of the level the player is on.
        if (_player.LocalEntity is not { } player
            || !_entity.TryGetComponent<TransformComponent>(player, out var xform)
            || xform.MapID != args.MapId)
            return false;

        var submerged = _entity.TryGetComponent<CEBreathComponent>(player, out var breath) && breath.Submerged;

        var now = _timing.RealTime;
        var elapsed = (float) Math.Min((now - _lastUpdate).TotalSeconds, 0.1);
        _lastUpdate = now;

        var step = elapsed / FadeTime;
        _strength = Math.Clamp(_strength + (submerged ? step : -step), 0f, 1f);

        return _strength > 0f;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (ScreenTexture == null)
            return;

        _shader.SetParameter("SCREEN_TEXTURE", ScreenTexture);
        _shader.SetParameter("strength", _strength);

        var handle = args.WorldHandle;
        handle.UseShader(_shader);
        handle.DrawRect(args.WorldBounds, Color.White);
        handle.UseShader(null);
    }
}
