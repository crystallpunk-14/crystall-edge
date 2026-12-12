using Content.Shared.Eye;
using Content.Shared.StatusEffectNew;
using Content.Shared.StatusEffectNew.Components;

namespace Content.Shared._CE.StatusEffect.Eye;

public sealed partial class CEViewLayerStatusEffectSystem : EntitySystem
{
    [Dependency] private SharedEyeSystem _eye = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    /// <summary>
    /// The visibility layers the entity currently sees through its status effects.
    /// </summary>
    public int GetViewLayers(Entity<StatusEffectContainerComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return 0;

        var layers = 0;
        foreach (var effect in _statusEffects.EnumerateStatusEffects<CEViewLayerStatusEffectComponent>(ent))
        {
            layers |= effect.Comp2.Layers;
        }

        return layers;
    }

    /// <summary>
    /// Whether the entity currently sees all of the given visibility layers through its status effects.
    /// </summary>
    public bool HasViewLayers(Entity<StatusEffectContainerComponent?> ent, int layers)
    {
        return (GetViewLayers(ent) & layers) == layers;
    }

    [SubscribeLocalEvent]
    private void OnGetVisMask(Entity<StatusEffectContainerComponent> ent, ref GetVisMaskEvent args)
    {
        args.VisibilityMask |= GetViewLayers((ent.Owner, ent.Comp));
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
