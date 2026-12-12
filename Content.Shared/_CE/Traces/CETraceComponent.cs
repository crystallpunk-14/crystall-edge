using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._CE.Traces;

/// <summary>
/// Records of what happened here: one per kind, hanging on whatever carries them: a floor tile carrier, a stain,
/// a puddle, a weapon, a person. Never networked: the texts and marks stay on the server and only reach a player
/// who reads the trace up close. Repeating the same kind does not add a record: the marks pile up and the age is renewed.
/// </summary>
[RegisterComponent]
public sealed partial class CETraceComponent : Component
{
    /// <summary>
    /// One record per kind, oldest kind first.
    /// </summary>
    [DataField]
    public List<CETraceRecord> Records = new();

    /// <summary>
    /// Delete the entity itself when the last record is gone, rather than only this component.
    /// For the invisible carriers lying on floor tiles.
    /// </summary>
    [DataField]
    public bool DeleteWhenEmpty;
}

[DataDefinition]
public sealed partial class CETraceRecord
{
    [DataField(required: true)]
    public ProtoId<CETraceKindPrototype> Kind;

    /// <summary>
    /// What the trace is about, for kinds whose text names something.
    /// </summary>
    [DataField]
    public string? Subject;

    /// <summary>
    /// The last marks collected, oldest first.
    /// </summary>
    [DataField]
    public List<ProtoId<CETraceMarkPrototype>> Marks = new();

    /// <summary>
    /// When the record was last left or renewed.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer))]
    public TimeSpan Updated;

    /// <summary>
    /// When the record expires. Null means it never does.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer))]
    public TimeSpan? Expires;
}
