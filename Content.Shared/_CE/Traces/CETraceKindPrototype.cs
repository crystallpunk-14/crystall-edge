using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Traces;

/// <summary>
/// What kind of thing happened (a fight, a death, a footstep) and how it reads. One kind may come from many different
/// actions on purpose: the trace never tells which of them it was.
/// </summary>
[Prototype("traceKind")]
public sealed partial class CETraceKindPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// What happened, as the reader sees it.
    /// </summary>
    [DataField(required: true)]
    public LocId What;

    /// <summary>
    /// The categories of marks that fit this kind.
    /// </summary>
    [DataField]
    public List<CETraceMarkCategory> Categories = new();

    /// <summary>
    /// How long a record of this kind lasts. Null means it stays until what carries it is gone.
    /// A source may override the moment it ends, and a repeat keeps the later of the two.
    /// </summary>
    [DataField]
    public TimeSpan? Lifetime;

    /// <summary>
    /// How many of the last marks a record keeps.
    /// </summary>
    [DataField]
    public int MaxMarks = 3;
}
