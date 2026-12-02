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
    /// City news the approved form makes: every resident gets each of them as a letter after the answers.
    /// Texts are already localized.
    /// </summary>
    public List<string> News = new();

    /// <summary>
    /// Why the form was refused, null while it is not. Set it before any change is made.
    /// </summary>
    public LocId? RejectReason;

    public void Reject(LocId reason)
    {
        RejectReason = reason;
    }

    /// <summary>
    /// Tells the whole city about a change of power. Call it only once the change is made.
    /// </summary>
    public void AddNews(LocId body, params (string, object)[] args)
    {
        News.Add(Loc.GetString(body, args));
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
/// Hires a resident into a job of a working department. Not for the head of a department: that is a change of the head.
/// </summary>
public sealed partial class CEFormHireEvent : CEFormEvent
{
    [DataField]
    public string ResidentField = "resident";

    [DataField]
    public string JobField = "job";

    /// <summary>
    /// Key of the sum field: the salary of the hired in the new department.
    /// </summary>
    [DataField]
    public string SalaryField = "salary";
}

/// <summary>
/// Sets the salary of every person of a working department, the head too. Whoever is not listed gets nothing assigned
/// and shares what is left of the budget.
/// </summary>
public sealed partial class CEFormSalariesEvent : CEFormEvent
{
    [DataField]
    public string DepartmentField = "department";

    [DataField]
    public string SalariesField = "salaries";
}

/// <summary>
/// Tells the sender the salaries of their working department.
/// </summary>
public sealed partial class CEFormSalaryReportEvent : CEFormEvent
{
    [DataField]
    public string DepartmentField = "department";
}

/// <summary>
/// Tells the sender the funding of their working department.
/// </summary>
public sealed partial class CEFormFundingEvent : CEFormEvent
{
    [DataField]
    public string DepartmentField = "department";
}

/// <summary>
/// Fires a resident from a working department: they become unemployed. Not for the head of a department.
/// </summary>
public sealed partial class CEFormFireEvent : CEFormEvent
{
    [DataField]
    public string ResidentField = "resident";
}

/// <summary>
/// The sender leaves their department of their own will and becomes unemployed. Works for a head too.
/// </summary>
public sealed partial class CEFormLeaveEvent : CEFormEvent;

/// <summary>
/// Removes the head of a working department, who becomes unemployed.
/// A successor may be named, without one the place of the head becomes empty.
/// </summary>
public sealed partial class CEFormOverthrowEvent : CEFormEvent
{
    /// <summary>
    /// The head who is removed.
    /// </summary>
    [DataField]
    public string HeadField = "head";

    [DataField]
    public string SuccessorField = "successor";
}

/// <summary>
/// Puts a resident on the empty place of the head of a working department.
/// </summary>
public sealed partial class CEFormAppointHeadEvent : CEFormEvent
{
    [DataField]
    public string CandidateField = "candidate";

    [DataField]
    public string JobField = "job";
}

/// <summary>
/// The sender, a head, gives the place to a successor and becomes unemployed.
/// </summary>
public sealed partial class CEFormTransferEvent : CEFormEvent
{
    [DataField]
    public string SuccessorField = "successor";
}

/// <summary>
/// Puts a resident on the empty place of the governor.
/// </summary>
public sealed partial class CEFormAppointGovernorEvent : CEFormEvent
{
    [DataField]
    public string CandidateField = "candidate";
}

/// <summary>
/// Removes the governor, who becomes unemployed. A successor may be named, without one the place becomes empty
/// and the first resident to join the round from the lobby takes it.
/// </summary>
public sealed partial class CEFormOverthrowGovernorEvent : CEFormEvent
{
    [DataField]
    public string SuccessorField = "successor";
}

/// <summary>
/// The sender, the governor, gives the place to a successor and becomes unemployed.
/// </summary>
public sealed partial class CEFormTransferGovernorEvent : CEFormEvent
{
    [DataField]
    public string SuccessorField = "successor";
}

/// <summary>
/// Declares a resident dead: they lose the job and the record shows them dead. The chancery does not check the body.
/// </summary>
public sealed partial class CEFormDeathEvent : CEFormEvent
{
    [DataField]
    public string ResidentField = "resident";
}

/// <summary>
/// The sender, declared dead, cancels it and becomes unemployed.
/// </summary>
public sealed partial class CEFormRevokeDeathEvent : CEFormEvent;
