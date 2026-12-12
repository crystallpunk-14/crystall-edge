using Content.Shared._CE.Footprints;
using Content.Shared.Body.Systems;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Traces;

/// <summary>
/// Traces of everyday interactions: walking, dragging a body, spilling blood. The footprint system only raises events.
/// </summary>
public sealed partial class CETraceSystem
{
    private static readonly ProtoId<CETraceKindPrototype> FootstepsKind = "Footsteps";
    private static readonly ProtoId<CETraceKindPrototype> DragKind = "Drag";
    private static readonly ProtoId<CETraceKindPrototype> BloodKind = "Blood";

    /// <summary>
    /// A print remembers who left it: the walker, or the dragged body.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnFootprintLeft(Entity<CETraceAuthorComponent> ent, ref CEFootprintLeftEvent args)
    {
        LeaveTraceOn(args.Lying ? DragKind : FootstepsKind, args.Print, ent);
    }

    /// <summary>
    /// A splatter print or a puddle remembers whose blood it is.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnBloodStained(Entity<CETraceAuthorComponent> ent, ref CEBloodStainedEvent args)
    {
        LeaveTraceOn(BloodKind, args.Stain, ent);
    }

    /// <summary>
    /// A puddle of bleeding blood remembers whose blood it is.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnBloodSpilled(Entity<CETraceAuthorComponent> ent, ref CEBloodSpilledEvent args)
    {
        LeaveTraceOn(BloodKind, args.Puddle, ent);
    }

    /// <summary>
    /// A puddle swallowing a print takes over what it remembered.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnFootprintMerged(Entity<CETraceComponent> ent, ref CEFootprintMergedEvent args)
    {
        AddRecords(args.Puddle, ent.Comp.Records);
    }
}
