using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Traces;

/// <summary>
/// What kind of vague hint about a person a mark is. A trace kind lists the categories that make sense for it,
/// and every action adds one mark from the categories its author actually has.
/// </summary>
public enum CETraceMarkCategory : byte
{
    /// <summary>
    /// The species: fur, feathers, a faint echo of mana.
    /// </summary>
    Race,

    /// <summary>
    /// A print of a boot, or of a bare foot or paw. Worn footwear replaces the bare one.
    /// </summary>
    Feet,

    /// <summary>
    /// Fibers, leather and other leftovers of worn clothes.
    /// </summary>
    Clothes,
}

/// <summary>
/// A hint about the author of a trace. Narrows the circle of suspects, never names anyone.
/// </summary>
[Prototype("traceMark")]
public sealed partial class CETraceMarkPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public CETraceMarkCategory Category;

    /// <summary>
    /// What the reader of the trace learns from this mark.
    /// </summary>
    [DataField(required: true)]
    public LocId Text;
}
