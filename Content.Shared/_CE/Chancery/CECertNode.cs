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
    /// Full name of a resident by record id, only for the texts of <see cref="CECertView"/>.
    /// </summary>
    public readonly Func<uint, string> GetName = getName;

    private List<CECertResident>? _residents;

    /// <summary>
    /// Everyone in the records of the city with the job they hold now, read once per context.
    /// </summary>
    public List<CECertResident> Residents => _residents ??= getResidents();

    /// <summary>
    /// The resident chosen in a resident field, null if the field is empty.
    /// </summary>
    public uint? GetResident(string? field)
    {
        return field != null && Values.TryGetValue(field, out var raw) && uint.TryParse(raw, out var id) ? id : null;
    }

    /// <summary>
    /// The job the resident chosen in a resident field holds now.
    /// </summary>
    public string? GetResidentJob(string? field)
    {
        if (GetResident(field) is not { } id)
            return null;

        foreach (var resident in Residents)
        {
            if (resident.Id == id)
                return resident.Job;
        }

        return null;
    }

    /// <summary>
    /// One person as the desk window shows them.
    /// </summary>
    public CECertPerson Person(uint id)
    {
        return new CECertPerson(GetName(id), Signed.Contains(id));
    }
}

/// <summary>
/// A resident as the certification sees them: record id, the job in the record and whether they are declared dead.
/// </summary>
public readonly record struct CECertResident(uint Id, string? Job, bool Dead = false);

/// <summary>
/// What a node of the certification tree is, for the desk window.
/// </summary>
[Serializable, NetSerializable]
public enum CECertViewKind : byte
{
    /// <summary>
    /// Every child must pass.
    /// </summary>
    All,

    /// <summary>
    /// One child is enough.
    /// </summary>
    Any,

    /// <summary>
    /// A state of the city that no signature changes.
    /// </summary>
    Condition,

    /// <summary>
    /// The signature of one of <see cref="CECertView.People"/>.
    /// </summary>
    Signer,

    /// <summary>
    /// <see cref="CECertView.Need"/> signatures of <see cref="CECertView.People"/>.
    /// </summary>
    Threshold,

    /// <summary>
    /// <see cref="CECertView.Need"/> of the children, the votes of the departments.
    /// </summary>
    Council,
}

/// <summary>
/// A node of the certification tree as it stands right now: the desk window draws it, the chancery reads whether it passed.
/// </summary>
[Serializable, NetSerializable]
public sealed class CECertView
{
    public CECertViewKind Kind;

    /// <summary>
    /// The name of the way of certification this node starts, null if it starts none.
    /// </summary>
    public string? Title;

    /// <summary>
    /// The condition, who signs, or the group that signs.
    /// </summary>
    public string Text = string.Empty;

    /// <summary>
    /// The department this node is the vote of, for the votes of the council.
    /// </summary>
    public string? Department;

    public bool Passed;

    public int Have;

    public int Need;

    public List<CECertPerson> People = new();

    public List<CECertView> Children = new();

    public static CECertView Condition(string text, bool passed)
    {
        return new CECertView { Kind = CECertViewKind.Condition, Text = text, Passed = passed };
    }
}

/// <summary>
/// A person who may sign, by name, and whether they have.
/// </summary>
[Serializable, NetSerializable]
public readonly record struct CECertPerson(string Name, bool Signed);

/// <summary>
/// A node of the certification tree: it passes when the form has enough signatures.
/// The tree is data, so a new form or level of power needs no new logic.
/// </summary>
[ImplicitDataDefinitionForInheritors]
[MeansImplicitUse]
public abstract partial class CECertNode
{
    /// <summary>
    /// The name of the way of certification this node starts, shown as a card in the desk window.
    /// </summary>
    [DataField]
    public LocId? Title;

    public bool Check(CECertContext ctx)
    {
        return Describe(ctx).Passed;
    }

    /// <summary>
    /// Checks the node and everything it consists of.
    /// </summary>
    public CECertView Describe(CECertContext ctx)
    {
        var view = Build(ctx);
        if (Title is { } title)
            view.Title = Loc.GetString(title);

        return view;
    }

    protected abstract CECertView Build(CECertContext ctx);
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

    protected override CECertView Build(CECertContext ctx)
    {
        if (Field == null)
        {
            var view = new CECertView { Kind = CECertViewKind.Signer, Text = Loc.GetString("ce-cert-signer-sender") };
            if (ctx.Sender is { } sender)
            {
                view.People.Add(ctx.Person(sender));
                view.Passed = ctx.Signed.Contains(sender);
            }

            return view;
        }

        if (Optional && (!ctx.Values.TryGetValue(Field, out var chosen) || string.IsNullOrEmpty(chosen)))
            return CECertView.Condition(Loc.GetString("ce-cert-signer-optional"), true);

        if (ctx.GetResident(Field) is not { } id)
            return CECertView.Condition(Loc.GetString("ce-cert-signer-unchosen"), false);

        return new CECertView
        {
            Kind = CECertViewKind.Signer,
            Text = Loc.GetString("ce-cert-signer-resident"),
            People = { ctx.Person(id) },
            Passed = ctx.Signed.Contains(id),
        };
    }
}

/// <summary>
/// Passes when every nested node passes.
/// </summary>
public sealed partial class CECertAllOf : CECertNode
{
    [DataField(required: true)]
    public List<CECertNode> Nodes = new();

    protected override CECertView Build(CECertContext ctx)
    {
        var view = new CECertView { Kind = CECertViewKind.All, Passed = true };
        foreach (var node in Nodes)
        {
            var child = node.Describe(ctx);
            view.Passed &= child.Passed;
            view.Children.Add(child);
        }

        return view;
    }
}

/// <summary>
/// Passes when at least one nested node passes. Order does not matter: it is "or" and "fallback" at once.
/// </summary>
public sealed partial class CECertAnyOf : CECertNode
{
    [DataField(required: true)]
    public List<CECertNode> Nodes = new();

    protected override CECertView Build(CECertContext ctx)
    {
        var view = new CECertView { Kind = CECertViewKind.Any };
        foreach (var node in Nodes)
        {
            var child = node.Describe(ctx);
            view.Passed |= child.Passed;
            view.Children.Add(child);
        }

        return view;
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

    /// <summary>
    /// Key of a resident field: that resident never certifies, the one the form is about does not vote on it.
    /// </summary>
    [DataField]
    public string? ExcludeField;

    [DataField]
    public float Fraction = 2f / 3f;

    protected override CECertView Build(CECertContext ctx)
    {
        if (!TryGetDepartment(ctx, out var work))
            return CECertView.Condition(Loc.GetString("ce-cert-department-unchosen"), false);

        var departmentName = Loc.GetString(ctx.Proto.Index(work.Department).Name);
        var excluded = ctx.GetResident(ExcludeField);

        var heads = new List<uint>();
        var staff = new List<uint>();
        foreach (var resident in ctx.Residents)
        {
            if (resident.Id == excluded || resident.Dead)
                continue;

            if (resident.Job == work.Head.Id)
                heads.Add(resident.Id);
            else if (work.IsStaff(ctx.Proto, resident.Job))
                staff.Add(resident.Id);
        }

        if (heads.Count > 0)
        {
            var view = new CECertView
            {
                Kind = CECertViewKind.Signer,
                Text = Loc.GetString("ce-cert-department-head", ("department", departmentName)),
                Department = departmentName,
            };
            foreach (var head in heads)
            {
                view.People.Add(ctx.Person(head));
                view.Passed |= ctx.Signed.Contains(head);
            }

            return view;
        }

        if (staff.Count == 0)
        {
            var empty = CECertView.Condition(Loc.GetString("ce-cert-department-empty", ("department", departmentName)), false);
            empty.Department = departmentName;
            return empty;
        }

        var threshold = new CECertView
        {
            Kind = CECertViewKind.Threshold,
            Text = Loc.GetString("ce-cert-department-staff", ("department", departmentName)),
            Department = departmentName,
            Need = Math.Max(1, (int) MathF.Ceiling(staff.Count * Fraction)),
        };
        foreach (var member in staff)
        {
            threshold.People.Add(ctx.Person(member));
            if (ctx.Signed.Contains(member))
                threshold.Have++;
        }

        threshold.Passed = threshold.Have >= threshold.Need;
        return threshold;
    }

    private bool TryGetDepartment(CECertContext ctx, [NotNullWhen(true)] out CEWorkDepartmentPrototype? work)
    {
        work = null;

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

        string? job = null;
        if (JobField != null)
            ctx.Values.TryGetValue(JobField, out job);
        else if (ResidentField != null)
            job = ctx.GetResidentJob(ResidentField);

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

    protected override CECertView Build(CECertContext ctx)
    {
        if (ctx.RefDepth >= MaxDepth)
            return CECertView.Condition(Loc.GetString("ce-cert-ref-loop"), false);

        var rule = ctx.Proto.Index(Rule);
        ctx.RefDepth++;
        try
        {
            var view = rule.Root.Describe(ctx);
            if (rule.Name is { } name && view.Title == null)
                view.Title = Loc.GetString(name);

            return view;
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

    protected override CECertView Build(CECertContext ctx)
    {
        var members = Group.GetMembers(ctx);
        var groupName = Loc.GetString(Group.Name);
        if (members.Count == 0)
            return CECertView.Condition(Loc.GetString("ce-cert-threshold-empty", ("group", groupName)), false);

        var need = Strict
            ? (int) MathF.Floor(members.Count * Fraction) + 1
            : Math.Max(1, (int) MathF.Ceiling(members.Count * Fraction));

        var view = new CECertView
        {
            Kind = CECertViewKind.Threshold,
            Text = groupName,
            Need = Math.Min(Math.Max(1, need), members.Count),
        };
        foreach (var member in members)
        {
            view.People.Add(ctx.Person(member));
            if (ctx.Signed.Contains(member))
                view.Have++;
        }

        view.Passed = view.Have >= view.Need;
        return view;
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
    /// The name of the way of certification the rule is, unless the node that refers to it names it.
    /// </summary>
    [DataField]
    public LocId? Name;

    [DataField(required: true)]
    public CECertNode Root = default!;
}
