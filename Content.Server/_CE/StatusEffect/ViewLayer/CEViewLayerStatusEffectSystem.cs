using Content.Shared._CE.StatusEffect.ViewLayer;
using Content.Shared.Eye;
using Content.Shared.StatusEffectNew;
using Content.Shared.StatusEffectNew.Components;

namespace Content.Server._CE.StatusEffect.ViewLayer;

public sealed partial class CEViewLayerStatusEffectSystem : EntitySystem
{
    [Dependency] private SharedEyeSystem _eye = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    [SubscribeLocalEvent]
    private void OnGetVisMask(Entity<StatusEffectContainerComponent> ent, ref GetVisMaskEvent args)
    {
        var layers = 0;
        foreach (var effect in _statusEffects.EnumerateStatusEffects<CEViewLayerStatusEffectComponent>((uid, container)))
        {
            layers |= effect.Comp2.Layers;
        }

        args.VisibilityMask |= layers;
    }

    [SubscribeLocalEvent]
    private void OnApplied(Entity<CEViewLayerStatusEffectComponent> ent, ref StatusEffectAppliedEvent args)
    {
        _eye.RefreshVisibilityMask(args.Target);
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<CEViewLayerStatusEffectComponent> ent, ref StatusEffectRemovedEvent args)
    {
        // Already out of the status effect container here, so the mask only sees the other active effects.
        if (!TerminatingOrDeleted(args.Target))
            _eye.RefreshVisibilityMask(args.Target);
    }
}
