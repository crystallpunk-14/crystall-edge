using Content.Shared._CE.DarkSoul;
using Content.Shared.StatusEffectNew;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Player;

namespace Content.Client._CE.DarkSoul;

public sealed partial class CEDarkSoulSightSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IOverlayManager _overlayMan = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    private CEDarkSoulSightOverlay? _overlay;

    [SubscribeLocalEvent]
    private void OnApplied(Entity<CEDarkSoulSightStatusEffectComponent> ent, ref StatusEffectAppliedEvent args)
    {
        if (args.Target == _player.LocalEntity)
            AddOverlay();
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<CEDarkSoulSightStatusEffectComponent> ent, ref StatusEffectRemovedEvent args)
    {
        // Already out of the status effect container here, so this only sees the other active effects.
        if (args.Target == _player.LocalEntity && !_statusEffects.HasEffectComp<CEDarkSoulSightStatusEffectComponent>(args.Target))
            _overlay?.Fade();
    }

    [SubscribeLocalEvent]
    private void OnPlayerAttached(LocalPlayerAttachedEvent args)
    {
        if (_statusEffects.HasEffectComp<CEDarkSoulSightStatusEffectComponent>(args.Entity))
            AddOverlay();
    }

    [SubscribeLocalEvent]
    private void OnPlayerDetached(LocalPlayerDetachedEvent args)
    {
        RemoveOverlay();
    }

    public override void FrameUpdate(float frameTime)
    {
        if (_overlay is { FadedOut: true })
            RemoveOverlay();
    }

    private void AddOverlay()
    {
        if (_overlay != null)
        {
            _overlay.Active = true;
            return;
        }

        _overlay = new CEDarkSoulSightOverlay();
        _overlayMan.AddOverlay(_overlay);
    }

    private void RemoveOverlay()
    {
        if (_overlay == null)
            return;

        _overlayMan.RemoveOverlay(_overlay);
        _overlay = null;
    }
}
