using Content.Shared.Inventory;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Traces;

/// <summary>
/// Raised on the author of a trace to collect the marks of everything they wear. Relayed to all worn slots except pockets.
/// </summary>
public sealed class CECollectTraceMarksEvent : EntityEventArgs, IInventoryRelayEvent
{
    public SlotFlags TargetSlots => SlotFlags.WITHOUT_POCKET;

    public readonly List<ProtoId<CETraceMarkPrototype>> Marks = new();
}
