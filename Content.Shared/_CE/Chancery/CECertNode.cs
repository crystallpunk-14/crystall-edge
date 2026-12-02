using System.Diagnostics.CodeAnalysis;
using JetBrains.Annotations;
using Robust.Shared.Serialization;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Chancery;

/// <summary>
/// Everything a certification check may look at. Built by the chancery for every form at dawn.
/// </summary>
public sealed class CECertContext(
    IPrototypeManager proto,
    EntityUid station,
    uint? sender,
    HashSet<uint> signed,
    Dictionary<string, string> values,
    Func<uint, string> getName,
    Func<List<CECertResident>> getResidents)
{
    public readonly IPrototypeManager Proto = proto;
    public readonly EntityUid Station = station;

    /// <summary>
    /// Record id of whoever sent the form, null if they have no record.
    /// </summary>
    public readonly uint? Sender = sender;

    /// <summary>
    /// How deep the rules refer to each other right now, a rule that refers to itself must not run forever.
    /// </summary>
    public int RefDepth;

    /// <summary>
    /// Record ids of everyone who signed the paper.
    /// </summary>
    public readonly HashSet<uint> Signed = signed;

    public readonly Dictionary<string, string> Values = values;

    /// <summary>
    /// Full name of a resident by record id, only for the texts of <see cref="CECertLine"/>.
    /// </summary>
    public readonly Func<uint, string> GetName = getName;

    private List<CECertResident>? _residents;

    /// <summary>
    /// Everyone in the records of the city with the job they hold now, read once per context.
    /// </summary>
    public List<CECertResident> Residents => _residents ??= getResidents();
}

/// <summary>
/// A resident as the certification sees them: record id, the job in the record and whether they are declared dead.
/// </summary>
public readonly record struct CECertResident(uint Id, string? Job, bool Dead = false);

/// <summary>
/// One line of the checklist the accounting desk shows: what is required and whether the paper has it already.
/// </summary>
[Serializable, NetSerializable]
public readonly record struct CECertLine(string Text, int Depth, bool Passed);

/// <summary>
/// A node of the certification tree: it passes when the form has enough signatures.
/// The tree is data, so a new form or level of power needs no new logic.
/// </summary>
[ImplicitDataDefinitionForInheritors]
[MeansImplicitUse]
public abstract partial class CECertNode
{
    public bool Check(CECertContext ctx)
    {
        return Describe(ctx, new List<CECertLine>(), 0);
    }

    /// <summary>
    /// Checks the node and appends its checklist lines, the node itself first and what it consists of below.
    /// </summary>
    /// <returns>Whether the node passes.</returns>
    public abstract bool Describe(CECertContext ctx, List<CECertLine> lines, int depth);
}

/// <summary>
/// A personal signature of one resident: the sender of the form or the resident chosen in a field.
/// </summary>
public sealed partial class CECertSigner : CECertNode
{
    /// <summary>
    /// Key of a resident field. The sender of the form if empty.
    /// </summary>
    [DataField]
    public string? Field;

    /// <summary>
    /// The field may stay empty: then nobody has to sign, but a resident who is chosen always signs.
    /// </summary>
    [DataField]
    public bool Optional;

    public override bool Describe(CECertContext ctx, List<CECertLine> lines, int depth)
    {
        if (Field == null)
        {
            var passed = ctx.Sender is { } sender && ctx.Signed.Contains(sender);
            lines.Add(new CECertLine(Loc.GetString("ce-cert-signer-sender"), depth, passed));
            return passed;
        }

        if (Optional && (!ctx.Values.TryGetValue(Field, out var chosen) || string.IsNullOrEmpty(chosen)))
        {
            lines.Add(new CECertLine(Loc.GetString("ce-cert-signer-optional"), depth, true));
            return true;
        }

        if (!ctx.Values.TryGetValue(Field, out var raw) || !uint.TryParse(raw, out var id))
        {
            lines.Add(new CECertLine(Loc.GetString("ce-cert-signer-unchosen"), depth, false));
            return false;
        }

        var signed = ctx.Signed.Contains(id);
        lines.Add(new CECertLine(Loc.GetString("ce-cert-signer-resident", ("name", ctx.GetName(id))), depth, signed));
        return signed;
    }
}

/// <summary>
/// Passes when every nested node passes.
/// </summary>
public sealed partial class CECertAllOf : CECertNode
{
    [DataField(required: true)]
    public List<CECertNode> Nodes = new();

    public override bool Describe(CECertContext ctx, List<CECertLine> lines, int depth)
    {
        var index = lines.Count;
        lines.Add(default);

        var passed = true;
        foreach (var node in Nodes)
        {
            passed &= node.Describe(ctx, lines, depth + 1);
        }

        lines[index] = new CECertLine(Loc.GetString("ce-cert-all"), depth, passed);
        return passed;
    }
}

/// <summary>
/// Passes when at least one nested node passes. Order does not matter: it is "or" and "fallback" at once.
/// </summary>
public sealed partial class CECertAnyOf : CECertNode
{
    [DataField(required: true)]
    public List<CECertNode> Nodes = new();

    public override bool Describe(CECertContext ctx, List<CECertLine> lines, int depth)
    {
        var index = lines.Count;
        lines.Add(default);

        var passed = false;
        foreach (var node in Nodes)
        {
            passed |= node.Describe(ctx, lines, depth + 1);
        }

        lines[index] = new CECertLine(Loc.GetString("ce-cert-any"), depth, passed);
        return passed;
    }
}

/// <summary>
/// Certification of a working department: the signature of its head, and while the department has no head,
/// the signatures of a share of its staff. The department is the one of the job chosen in a field of the form
/// or of the job a chosen resident holds now.
/// </summary>
public sealed partial class CECertDepartment : CECertNode
{
    /// <summary>
    /// Key of a job field: the department of that job certifies.
    /// </summary>
    [DataField]
    public string? JobField;

    /// <summary>
    /// Key of a resident field: the department of the job the resident holds now certifies.
    /// </summary>
    [DataField]
    public string? ResidentField;

    /// <summary>
    /// A fixed department, for the nodes that count departments one by one.
    /// </summary>
    [DataField]
    public ProtoId<CEWorkDepartmentPrototype>? Work;

    /// <summary>
    /// Key of a <see cref="CEFormFieldWorkDepartment"/> field: the department chosen there certifies.
    /// </summary>
    [DataField]
    public string? DepartmentField;

    [DataField]
    public float Fraction = 2f / 3f;

    public override bool Describe(CECertContext ctx, List<CECertLine> lines, int depth)
    {
        if (!TryGetDepartment(ctx, out var work))
        {
            lines.Add(new CECertLine(Loc.GetString("ce-cert-department-unchosen"), depth, false));
            return false;
        }

        var departmentName = Loc.GetString(ctx.Proto.Index(work.Department).Name);

        var heads = new List<uint>();
        var staff = new List<uint>();
        foreach (var resident in ctx.Residents)
        {
            if (resident.Job == work.Head.Id)
                heads.Add(resident.Id);
            else if (work.IsStaff(ctx.Proto, resident.Job))
                staff.Add(resident.Id);
        }

        if (heads.Count > 0)
        {
            var signed = false;
            foreach (var head in heads)
            {
                signed |= ctx.Signed.Contains(head);
            }

            lines.Add(new CECertLine(Loc.GetString("ce-cert-department-head",
                    ("department", departmentName),
                    ("name", ctx.GetName(heads[0]))),
                depth,
                signed));
            return signed;
        }

        if (staff.Count == 0)
        {
            lines.Add(new CECertLine(Loc.GetString("ce-cert-threshold-empty", ("group", departmentName)), depth, false));
            return false;
        }

        var need = Math.Max(1, (int) MathF.Ceiling(staff.Count * Fraction));
        var have = 0;
        foreach (var member in staff)
        {
            if (ctx.Signed.Contains(member))
                have++;
        }

        var passed = have >= need;
        lines.Add(new CECertLine(Loc.GetString("ce-cert-department-staff",
                ("department", departmentName),
                ("have", have),
                ("need", need),
                ("total", staff.Count)),
            depth,
            passed));
        return passed;
    }

    private bool TryGetDepartment(CECertContext ctx, [NotNullWhen(true)] out CEWorkDepartmentPrototype? work)
    {
        work = null;
        string? job = null;

        if (Work is { } fixedWork)
        {
            work = ctx.Proto.Index(fixedWork);
            return true;
        }

        if (DepartmentField != null)
        {
            return ctx.Values.TryGetValue(DepartmentField, out var departmentId) &&
                   ctx.Proto.TryIndex<CEWorkDepartmentPrototype>(departmentId, out work);
        }

        if (JobField != null)
        {
            ctx.Values.TryGetValue(JobField, out job);
        }
        else if (ResidentField != null &&
                 ctx.Values.TryGetValue(ResidentField, out var raw) &&
                 uint.TryParse(raw, out var id))
        {
            foreach (var resident in ctx.Residents)
            {
                if (resident.Id == id)
                {
                    job = resident.Job;
                    break;
                }
            }
        }

        return CEWorkDepartmentPrototype.TryFindByJob(ctx.Proto, job, out work);
    }
}

/// <summary>
/// Reuses a named rule, so a council or a petition is written once.
/// </summary>
public sealed partial class CECertRef : CECertNode
{
    private const int MaxDepth = 16;

    [DataField(required: true)]
    public ProtoId<CECertRulePrototype> Rule;

    public override bool Describe(CECertContext ctx, List<CECertLine> lines, int depth)
    {
        if (ctx.RefDepth >= MaxDepth)
            return false;

        var rule = ctx.Proto.Index(Rule);
        ctx.RefDepth++;
        try
        {
            if (rule.Name == null)
                return rule.Root.Describe(ctx, lines, depth);

            var index = lines.Count;
            lines.Add(default);

            var passed = rule.Root.Describe(ctx, lines, depth + 1);
            lines[index] = new CECertLine(Loc.GetString(rule.Name.Value), depth, passed);
            return passed;
        }
        finally
        {
            ctx.RefDepth--;
        }
    }
}

/// <summary>
/// Passes when a share of a group of residents has signed, rounded up, at least one signature.
/// </summary>
public sealed partial class CECertThreshold : CECertNode
{
    [DataField(required: true)]
    public CESignerGroup Group = default!;

    [DataField(required: true)]
    public float Fraction;

    /// <summary>
    /// More than the fraction instead of at least the fraction: with 0.5 it is more than half of the group.
    /// </summary>
    [DataField]
    public bool Strict;

    public override bool Describe(CECertContext ctx, List<CECertLine> lines, int depth)
    {
        var members = Group.GetMembers(ctx);
        var groupName = Loc.GetString(Group.Name);
        if (members.Count == 0)
        {
            lines.Add(new CECertLine(Loc.GetString("ce-cert-threshold-empty", ("group", groupName)), depth, false));
            return false;
        }

        var need = Strict
            ? (int) MathF.Floor(members.Count * Fraction) + 1
            : Math.Max(1, (int) MathF.Ceiling(members.Count * Fraction));
        need = Math.Min(Math.Max(1, need), members.Count);
        var have = 0;
        foreach (var member in members)
        {
            if (ctx.Signed.Contains(member))
                have++;
        }

        var passed = have >= need;
        lines.Add(new CECertLine(Loc.GetString("ce-cert-threshold",
                ("group", groupName),
                ("have", have),
                ("need", need),
                ("total", members.Count)),
            depth,
            passed));
        return passed;
    }
}

/// <summary>
/// A group of residents counted by <see cref="CECertThreshold"/>: a department, the whole city and so on.
/// </summary>
[ImplicitDataDefinitionForInheritors]
[MeansImplicitUse]
public abstract partial class CESignerGroup
{
    /// <summary>
    /// How the group is named in the checklist, for example "the staff of the hospital".
    /// </summary>
    public abstract LocId Name { get; }

    /// <returns>Record ids of the members of the group at this moment.</returns>
    public abstract HashSet<uint> GetMembers(CECertContext ctx);
}

/// <summary>
/// A named certification rule, to be referenced with <see cref="CECertRef"/>.
/// </summary>
[Prototype("certRule")]
public sealed partial class CECertRulePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// How the rule is named in the checklist. Without a name the rule is shown as its content.
    /// </summary>
    [DataField]
    public LocId? Name;

    [DataField(required: true)]
    public CECertNode Root = default!;
}
