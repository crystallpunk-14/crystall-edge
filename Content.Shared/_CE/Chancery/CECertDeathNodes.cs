using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Chancery;

/// <summary>
/// Passes when the resident chosen in a field is, or is not, the head of a working department.
/// Lets one form ask for different signatures for a head and for everyone else.
/// </summary>
public sealed partial class CECertTargetRank : CECertNode
{
    [DataField(required: true)]
    public string Field = string.Empty;

    /// <summary>
    /// Whether the chosen resident must be a head to pass.
    /// </summary>
    [DataField]
    public bool Head;

    public override bool Describe(CECertContext ctx, List<CECertLine> lines, int depth)
    {
        var text = Loc.GetString(Head ? "ce-cert-target-head" : "ce-cert-target-not-head");

        var passed = false;
        if (ctx.Values.TryGetValue(Field, out var raw) && uint.TryParse(raw, out var id))
        {
            foreach (var resident in ctx.Residents)
            {
                if (resident.Id != id)
                    continue;

                passed = IsHead(ctx.Proto, resident.Job) == Head;
                break;
            }
        }

        lines.Add(new CECertLine(text, depth, passed));
        return passed;
    }

    private static bool IsHead(IPrototypeManager proto, string? job)
    {
        return CEWorkDepartmentPrototype.TryFindByJob(proto, job, out var work) && work.Head.Id == job;
    }
}

/// <summary>
/// Passes when someone who holds the head job of a working department has signed. Unlike
/// <see cref="CECertDepartment"/> it never falls back to the staff.
/// </summary>
public sealed partial class CECertHead : CECertNode
{
    [DataField(required: true)]
    public ProtoId<CEWorkDepartmentPrototype> Work;

    public override bool Describe(CECertContext ctx, List<CECertLine> lines, int depth)
    {
        var work = ctx.Proto.Index(Work);
        var departmentName = Loc.GetString(ctx.Proto.Index(work.Department).Name);

        var passed = false;
        uint? head = null;
        foreach (var resident in ctx.Residents)
        {
            if (resident.Job != work.Head.Id)
                continue;

            head ??= resident.Id;
            passed |= ctx.Signed.Contains(resident.Id);
        }

        var text = head is { } id
            ? Loc.GetString("ce-cert-department-head", ("department", departmentName), ("name", ctx.GetName(id)))
            : Loc.GetString("ce-cert-head-vacant", ("department", departmentName));
        lines.Add(new CECertLine(text, depth, passed));
        return passed;
    }
}

/// <summary>
/// Everyone who works in a working department, the head included.
/// </summary>
public sealed partial class CESignerGroupWork : CESignerGroup
{
    [DataField(required: true)]
    public ProtoId<CEWorkDepartmentPrototype> Work;

    [DataField(required: true)]
    public LocId GroupName;

    public override LocId Name => GroupName;

    public override HashSet<uint> GetMembers(CECertContext ctx)
    {
        var work = ctx.Proto.Index(Work);
        var result = new HashSet<uint>();
        foreach (var resident in ctx.Residents)
        {
            if (resident.Job == work.Head.Id || work.IsStaff(ctx.Proto, resident.Job))
                result.Add(resident.Id);
        }

        return result;
    }
}
