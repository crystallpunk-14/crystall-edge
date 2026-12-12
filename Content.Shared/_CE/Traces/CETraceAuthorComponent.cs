using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Traces;

/// <summary>
/// Lets the entity be the author of traces: lists the marks its body gives away.
/// </summary>
[RegisterComponent]
public sealed partial class CETraceAuthorComponent : Component
{
    /// <summary>
    /// Marks of the body itself, such as the species.
    /// </summary>
    [DataField]
    public List<ProtoId<CETraceMarkPrototype>> Marks = new();

    /// <summary>
    /// Marks of the bare feet. Dropped while any worn clothing gives a <see cref="CETraceMarkCategory.Feet"/> mark.
    /// </summary>
    [DataField]
    public List<ProtoId<CETraceMarkPrototype>> BareFootMarks = new();
}
