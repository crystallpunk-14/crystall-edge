using Content.Shared._CE.Farming.Components;
using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._CE.Farming.Planter;

/// <summary>
/// Raised on the planter on every update of the plant inside, to feed it.
/// </summary>
[ByRefEvent]
public readonly record struct CEPlanterResourceEvent(Entity<CEPlantComponent> Plant);

/// <summary>
/// Raised on the planter to check whether it accepts a plant.
/// </summary>
[ByRefEvent]
public record struct CEPlanterPlantAttemptEvent(EntityPrototype Plant, LocId? CancelReason = null);

/// <summary>
/// Raised on a worn entity clicked in the strip menu. Handling it prevents the entity from being stripped.
/// </summary>
[ByRefEvent]
public record struct CEStripSlotUseEvent(EntityUid User, bool Handled = false);

/// <summary>
/// Growth boost of the plant inside the performer.
/// </summary>
public sealed partial class CEPlantBoostActionEvent : InstantActionEvent;

[Serializable, NetSerializable]
public sealed partial class CEPlanterPlantDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class CEPlantUprootDoAfterEvent : SimpleDoAfterEvent;
