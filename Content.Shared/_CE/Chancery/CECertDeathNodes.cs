using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Chancery;

/// <summary>
/// The place of a resident in the city, as far as the forms care.
/// </summary>
public enum CERank
{
    /// <summary>
    /// Neither a head of a working department nor the governor.
    /// </summary>
    Ordinary,
    Head,
    Governor,
}

/// <summary>
/// Passes when the resident chosen in a field has the rank. Lets one form ask for different signatures
/// for the governor, a head and for everyone else.
/// </summary>
public sealed partial class CECertTargetRank : CECertNode
{
    [DataField(required: true)]
    public string Field = string.Empty;

    [DataField(required: true)]
    public CERank Rank;

    public override bool Describe(CECertContext ctx, List<CECertLine> lines, int depth)
    {
        var text = Loc.GetString(Rank switch
        {
            CERank.Governor => "ce-cert-target-governor",
            CERank.Head => "ce-cert-target-head",
            _ => "ce-cert-target-ordinary",
        });

        var passed = false;
        if (ctx.Values.TryGetValue(Field, out var raw) && uint.TryParse(raw, out var id))
        {
            foreach (var resident in ctx.Residents)
            {
                if (resident.Id != id)
                    continue;

                passed = GetRank(ctx.Proto, resident.Job) == Rank;
                break;
            }
        }

        lines.Add(new CECertLine(text, depth, passed));
        return passed;
    }

    public static CERank GetRank(IPrototypeManager proto, string? job)
    {
        if (job == CEGovernor.Job.Id)
            return CERank.Governor;

        return CEWorkDepartmentPrototype.TryFindByJob(proto, job, out var work) && work.Head.Id == job
            ? CERank.Head
            : CERank.Ordinary;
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
