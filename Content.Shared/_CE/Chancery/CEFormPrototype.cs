using Content.Shared.Roles;
using JetBrains.Annotations;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Chancery;

/// <summary>
/// A paper form the Imperial Chancery understands. The player picks the settings at the accounting desk,
/// signs the paper and sends it. At dawn the chancery checks the certification and raises <see cref="Event"/>.
/// </summary>
[Prototype("form")]
public sealed partial class CEFormPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public ProtoId<CEFormCategoryPrototype> Category;

    /// <summary>
    /// What the form does, shown when picking a form.
    /// </summary>
    [DataField(required: true)]
    public LocId Description;

    /// <summary>
    /// Who has to sign the form, in words, one item per line, shown when picking a form.
    /// The signatures themselves are checked by <see cref="Certification"/>.
    /// </summary>
    [DataField(required: true)]
    public List<LocId> Requirements = new();

    /// <summary>
    /// Settings the player fills in at the desk. Their keys are the argument names of every text of the form.
    /// </summary>
    [DataField]
    public List<CEFormField> Fields = new();

    /// <summary>
    /// Who must sign the paper. Checked at dawn, against the records of that moment.
    /// </summary>
    [DataField(required: true)]
    public CECertNode Certification = default!;

    /// <summary>
    /// What the form does when it is approved. Raised by the chancery on the station, the handler checks that the form
    /// still applies and either does its work or calls <see cref="CEFormEvent.Reject"/> before touching anything.
    /// </summary>
    [DataField(required: true)]
    public CEFormEvent Event = default!;

    /// <summary>
    /// Text printed on the paper. Receives the fields as arguments.
    /// </summary>
    [DataField(required: true)]
    public LocId PaperText;

    [DataField(required: true)]
    public LocId ApprovedTitle;

    /// <summary>
    /// Receives the fields, <c>requester</c> and <c>form</c> as arguments.
    /// </summary>
    [DataField(required: true)]
    public LocId ApprovedText;

    [DataField(required: true)]
    public LocId RejectedTitle;

    /// <summary>
    /// Receives the fields, <c>requester</c>, <c>form</c> and <c>reason</c> as arguments.
    /// </summary>
    [DataField(required: true)]
    public LocId RejectedText;
}

/// <summary>
/// One setting of a form. Values are stored as strings and checked by the desk when they are set.
/// </summary>
[ImplicitDataDefinitionForInheritors]
[MeansImplicitUse]
public abstract partial class CEFormField
{
    /// <summary>
    /// Name of the setting: the key of its value and the argument name in the texts.
    /// </summary>
    [DataField(required: true)]
    public string Key = string.Empty;

    [DataField(required: true)]
    public LocId Label;
}

/// <summary>
/// A resident of the city. The value is the id of the city record.
/// </summary>
public sealed partial class CEFormFieldResident : CEFormField;

/// <summary>
/// A job of the city. The value is the job prototype id.
/// </summary>
public sealed partial class CEFormFieldJob : CEFormField
{
    /// <summary>
    /// Offer only the jobs of the staff of working departments, not the heads and not the jobs outside departments.
    /// </summary>
    [DataField]
    public bool StaffOnly;

    /// <summary>
    /// Offer only the jobs of the heads of working departments.
    /// </summary>
    [DataField]
    public bool HeadsOnly;

    public bool IsAllowed(IPrototypeManager proto, JobPrototype job)
    {
        if (!job.SetPreference)
            return false;

        if (HeadsOnly)
            return CEWorkDepartmentPrototype.TryFindByJob(proto, job.ID, out var headWork) && headWork.Head.Id == job.ID;

        return !StaffOnly ||
               CEWorkDepartmentPrototype.TryFindByJob(proto, job.ID, out var work) && work.IsStaff(proto, job.ID);
    }
}

/// <summary>
/// A sum of money in the smallest coins.
/// </summary>
public sealed partial class CEFormFieldSum : CEFormField
{
    public const int MaxSum = 1_000_000;
}
