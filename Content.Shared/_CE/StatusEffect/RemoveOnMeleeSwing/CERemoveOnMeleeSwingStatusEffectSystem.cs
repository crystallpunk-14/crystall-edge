using Content.Shared._CE.MeleeWeapon;
using Content.Shared.StatusEffectNew;

namespace Content.Shared._CE.StatusEffect.RemoveOnMeleeSwing;

public sealed partial class CERemoveOnMeleeSwingStatusEffectSystem : EntitySystem
{
    [SubscribeLocalEvent]
    private void OnAfterAttack(Entity<CERemoveOnMeleeSwingStatusEffectComponent> ent,
        ref StatusEffectRelayedEvent<CEAfterAttackEvent> args)
    {
        PredictedQueueDel(ent.Owner);
    }
}
