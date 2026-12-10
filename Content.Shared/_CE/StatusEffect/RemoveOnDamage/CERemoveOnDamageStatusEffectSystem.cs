using Content.Shared.Damage.Systems;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Timing;

namespace Content.Shared._CE.StatusEffect.RemoveOnDamage;

public sealed partial class CERemoveOnDamageStatusEffectSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;

    [SubscribeLocalEvent]
    private void OnDamageChanged(Entity<CERemoveOnDamageStatusEffectComponent> ent,
        ref StatusEffectRelayedEvent<DamageChangedEvent> args)
    {
        var damage = args.Args;
        if (_timing.ApplyingState ||
            !damage.InterruptsDoAfters ||
            !damage.DamageIncreased ||
            damage.DamageDelta is not { } delta ||
            delta.GetTotal() < ent.Comp.Threshold)
        {
            return;
        }

        PredictedQueueDel(ent.Owner);
    }
}
