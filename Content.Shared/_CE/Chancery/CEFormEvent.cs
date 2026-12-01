using JetBrains.Annotations;
using Content.Shared.StationRecords;

namespace Content.Shared._CE.Chancery;

/// <summary>
/// What an approved form does. A subclass is written once per form, in the prototype of the form it carries its settings,
/// and a system handles it on the station entity, the same way an instant action event works.
/// </summary>
[ImplicitDataDefinitionForInheritors]
[MeansImplicitUse]
public abstract partial class CEFormEvent : EntityEventArgs
{
    /// <summary>
    /// Values of the fields of the form, filled in by the chancery.
    /// </summary>
    public Dictionary<string, string> Values = new();

    /// <summary>
    /// Whoever sent the form, filled in by the chancery.
    /// </summary>
    public StationRecordKey Sender;

    public EntityUid Station;

    /// <summary>
    /// Residents who get the answer in addition to the sender. The handler adds everyone it affects.
    /// </summary>
    public HashSet<StationRecordKey> Recipients = new();

    /// <summary>
    /// Items sent by mail to residents once the answer letters are sent, so the letter is always the first thing in the mailbox.
    /// The items must already exist, for example on the mail storage map.
    /// </summary>
    public List<(StationRecordKey Recipient, EntityUid Parcel)> Parcels = new();

    /// <summary>
    /// Why the form was refused, null while it is not. Set it before any change is made.
    /// </summary>
    public LocId? RejectReason;

    public void Reject(LocId reason)
    {
        RejectReason = reason;
    }

    public void AddParcel(StationRecordKey recipient, EntityUid parcel)
    {
        Parcels.Add((recipient, parcel));
    }

    public void AddRecipient(StationRecordKey key)
    {
        Recipients.Add(key);
    }
}

/// <summary>
/// The test form: sends coins by mail to a resident. Removed together with the test form.
/// </summary>
public sealed partial class CEFormPetitionEvent : CEFormEvent
{
    [DataField]
    public string ResidentField = "resident";

    [DataField]
    public string SumField = "sum";
}
