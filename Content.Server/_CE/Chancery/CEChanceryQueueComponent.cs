using Content.Shared._CE.Chancery;
using Content.Shared.StationRecords;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Chancery;

/// <summary>
/// Papers sent to the Imperial Chancery and not processed yet. Lives on the station, the queue is handled at dawn.
/// </summary>
[RegisterComponent]
public sealed partial class CEChanceryQueueComponent : Component
{
    /// <summary>
    /// In the order of sending.
    /// </summary>
    [DataField]
    public List<CEChanceryEntry> Entries = new();
}

/// <summary>
/// What is left of a sent paper: the paper itself is gone.
/// </summary>
[DataDefinition]
public sealed partial class CEChanceryEntry
{
    /// <summary>
    /// Null only if a form is gone from the prototypes, it is refused as not made by form.
    /// </summary>
    [DataField]
    public ProtoId<CEFormPrototype>? Form;

    [DataField]
    public Dictionary<string, string> Values = new();

    /// <summary>
    /// Record ids of the signatures on the paper at the moment of sending.
    /// </summary>
    [DataField]
    public HashSet<uint> Signed = new();

    [DataField(required: true)]
    public StationRecordKey Sender;
}
