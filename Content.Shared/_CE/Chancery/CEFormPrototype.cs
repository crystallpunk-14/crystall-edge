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
public sealed partial class CEFormFieldResident : CEFormField
{
    /// <summary>
    /// Offer only the residents of these ranks, everyone if empty.
    /// </summary>
    [DataField]
    public List<CERank> Ranks = new();

    /// <summary>
    /// Offer only the staff of working departments: not the heads, the unemployed and the jobs outside departments.
    /// </summary>
    [DataField]
    public bool StaffOnly;

    /// <summary>
    /// Offer the residents declared dead too.
    /// </summary>
    [DataField]
    public bool AllowDead;

    public bool IsAllowed(IPrototypeManager proto, string? job, bool dead)
    {
        if (dead && !AllowDead)
            return false;

        if (Ranks.Count > 0 && !Ranks.Contains(CECertTargetRank.GetRank(proto, job)))
            return false;

        return !StaffOnly ||
               CEWorkDepartmentPrototype.TryFindByJob(proto, job, out var work) && work.IsStaff(proto, job);
    }
}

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
/// A working department. The value is the id of the <see cref="CEWorkDepartmentPrototype"/>.
/// </summary>
public sealed partial class CEFormFieldWorkDepartment : CEFormField;

/// <summary>
/// A salary for every person of a working department, chosen in another field of the form.
/// The value is a list of <c>record id:sum</c> pairs separated by commas, see <see cref="Parse"/>.
/// </summary>
public sealed partial class CEFormFieldSalaries : CEFormField
{
    /// <summary>
    /// Key of the <see cref="CEFormFieldWorkDepartment"/> field whose staff are listed.
    /// </summary>
    [DataField(required: true)]
    public string DepartmentField = string.Empty;

    public static string Serialize(IEnumerable<KeyValuePair<uint, int>> salaries)
    {
        var parts = new List<string>();
        foreach (var (id, sum) in salaries)
        {
            parts.Add($"{id}:{sum}");
        }

        return string.Join(',', parts);
    }

    /// <summary>
    /// False if the value is not a well-formed list of record ids and sums.
    /// </summary>
    public static bool TryParse(string value, out Dictionary<uint, int> result)
    {
        result = new Dictionary<uint, int>();
        if (value.Length == 0)
            return true;

        foreach (var part in value.Split(','))
        {
            var pair = part.Split(':');
            if (pair.Length != 2 ||
                !uint.TryParse(pair[0], out var id) ||
                !int.TryParse(pair[1], out var sum) ||
                sum < 0 ||
                sum > CEFormFieldSum.MaxSum ||
                !result.TryAdd(id, sum))
            {
                return false;
            }
        }

        return true;
    }
}

/// <summary>
/// How the funding of the city is shared: a sum for every working department and for the governor.
/// The value is a list of <c>line:sum</c> pairs separated by commas, where the line is the id of a working department
/// or <see cref="GovernorLine"/>, see <see cref="Parse"/>.
/// </summary>
public sealed partial class CEFormFieldFunding : CEFormField
{
    /// <summary>
    /// The line of the governor, the rest are ids of working departments.
    /// </summary>
    public const string GovernorLine = "governor";

    public static string Serialize(IEnumerable<KeyValuePair<string, int>> lines)
    {
        var parts = new List<string>();
        foreach (var (line, sum) in lines)
        {
            parts.Add($"{line}:{sum}");
        }

        return string.Join(',', parts);
    }

    /// <summary>
    /// False if the value is not a well-formed list of lines and sums.
    /// </summary>
    public static bool TryParse(string value, out Dictionary<string, int> result)
    {
        result = new Dictionary<string, int>();
        if (value.Length == 0)
            return true;

        foreach (var part in value.Split(','))
        {
            var pair = part.Split(':');
            if (pair.Length != 2 ||
                pair[0].Length == 0 ||
                !int.TryParse(pair[1], out var sum) ||
                sum < 0 ||
                sum > CEFormFieldSum.MaxSum ||
                !result.TryAdd(pair[0], sum))
            {
                return false;
            }
        }

        return true;
    }
}

/// <summary>
/// A sum of money in the smallest coins.
/// </summary>
public sealed partial class CEFormFieldSum : CEFormField
{
    public const int MaxSum = 1_000_000;
}
