using Content.Shared._CE.Traces;
using Content.Shared.Inventory;

namespace Content.Server._CE.Traces;

/// <summary>
/// Adds the marks of worn clothing to the marks an author of a trace is collected from.
/// </summary>
public sealed partial class CETraceClothingSystem : EntitySystem
{
    [SubscribeLocalEvent]
    private void OnCollectMarks(Entity<CETraceClothingComponent> ent, ref InventoryRelayedEvent<CECollectTraceMarksEvent> args)
    {
        args.Args.Marks.AddRange(ent.Comp.Marks);
    }
}
