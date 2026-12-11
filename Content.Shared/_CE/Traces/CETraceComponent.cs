using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Traces;

/// <summary>
/// A record of something that happened here, left on a tile or hanging on an item or a person.
/// Never networked: the texts and marks stay on the server and only reach a player who reads the trace up close.
/// Repeating the same kind in the same place does not create a new trace: the marks pile up and the age is renewed.
/// </summary>
[RegisterComponent]
public sealed partial class CETraceComponent : Component
{
    /// <summary>
    /// What happened, as the reader sees it.
    /// </summary>
    [DataField(required: true)]
    public LocId What;

    /// <summary>
    /// The categories of marks that fit this kind of trace.
    /// </summary>
    [DataField]
    public List<CETraceMarkCategory> Categories = new();

    /// <summary>
    /// Seconds until the trace disappears. Null means it stays until something removes it.
    /// A source may override it, and a repeat keeps the longer of the two.
    /// </summary>
    [DataField]
    public float? Lifetime;

    /// <summary>
    /// The last marks collected, oldest first. Never more than <see cref="MaxMarks"/>.
    /// </summary>
    [DataField]
    public List<ProtoId<CETraceMarkPrototype>> Marks = new();

    [DataField]
    public int MaxMarks = 3;

    /// <summary>
    /// When the trace was last left or renewed.
    /// </summary>
    [DataField]
    public TimeSpan Updated;
}
