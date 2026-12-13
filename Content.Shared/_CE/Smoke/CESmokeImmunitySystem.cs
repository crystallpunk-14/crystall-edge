using Content.Shared.Inventory;

namespace Content.Shared._CE.Smoke;

public sealed partial class CESmokeImmunitySystem : EntitySystem
{
    [SubscribeLocalEvent]
    private void OnExposureAttempt(Entity<CESmokeImmunityComponent> ent, ref InventoryRelayedEvent<CESmokeExposureAttemptEvent> args)
    {
        args.Args.Cancel();
    }
}

/// <summary>
/// Raised on an entity before a reagent cloud affects it.
/// </summary>
public sealed class CESmokeExposureAttemptEvent : CancellableEntityEventArgs, IInventoryRelayEvent
{
    public SlotFlags TargetSlots => SlotFlags.MASK;
}
