using Content.Shared.Mobs;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Timing;

namespace Content.Shared._CE.StatusEffect.RemoveOnMobStateChange;

public sealed partial class CERemoveOnMobStateChangeStatusEffectSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;

    [SubscribeLocalEvent]
    private void OnMobStateChanged(Entity<CERemoveOnMobStateChangeStatusEffectComponent> ent,
        ref StatusEffectRelayedEvent<MobStateChangedEvent> args)
    {
        if (!_timing.ApplyingState)
            PredictedQueueDel(ent.Owner);
    }
}
