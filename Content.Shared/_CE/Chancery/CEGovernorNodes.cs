using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Chancery;

/// <summary>
/// The governor: one place above the heads of the working departments, with no department of its own.
/// </summary>
public static class CEGovernor
{
    public static readonly ProtoId<JobPrototype> Job = "CEGovernor";
}

/// <summary>
/// Passes when the city has, or has not, a governor right now.
/// </summary>
public sealed partial class CECertGovernorPresent : CECertNode
{
    [DataField]
    public bool Present = true;

    public override bool Describe(CECertContext ctx, List<CECertLine> lines, int depth)
    {
        var exists = false;
        foreach (var resident in ctx.Residents)
        {
            if (resident.Job != CEGovernor.Job.Id)
                continue;

            exists = true;
            break;
        }

        var passed = exists == Present;
        lines.Add(new CECertLine(Loc.GetString(Present ? "ce-cert-governor-exists" : "ce-cert-governor-absent"), depth, passed));
        return passed;
    }
}

/// <summary>
/// Passes when the governor has signed. Never falls back to anybody else.
/// </summary>
public sealed partial class CECertGovernor : CECertNode
{
    public override bool Describe(CECertContext ctx, List<CECertLine> lines, int depth)
    {
        var passed = false;
        uint? governor = null;
        foreach (var resident in ctx.Residents)
        {
            if (resident.Job != CEGovernor.Job.Id)
                continue;

            governor ??= resident.Id;
            passed |= ctx.Signed.Contains(resident.Id);
        }

        var text = governor is { } id
            ? Loc.GetString("ce-cert-governor-signed", ("name", ctx.GetName(id)))
            : Loc.GetString("ce-cert-governor-vacant");
        lines.Add(new CECertLine(text, depth, passed));
        return passed;
    }
}

/// <summary>
/// The council of the heads: every working department with at least one worker has one vote, which is the signature
/// of its head or, while it has no head, the signatures of a share of its staff. Passes when a share of the departments
/// has voted. One rule for every form of the council.
/// </summary>
public sealed partial class CECertCouncil : CECertNode
{
    [DataField]
    public float Fraction = 2f / 3f;

    public override bool Describe(CECertContext ctx, List<CECertLine> lines, int depth)
    {
        var index = lines.Count;
        lines.Add(default);

        var total = 0;
        var have = 0;
        foreach (var work in GetDepartments(ctx))
        {
            var vote = new CECertDepartment { Work = work.ID, Fraction = Fraction };
            total++;
            if (vote.Describe(ctx, lines, depth + 1))
                have++;
        }

        var need = Math.Max(1, (int) MathF.Ceiling(total * Fraction));
        var passed = total > 0 && have >= need;
        lines[index] = new CECertLine(Loc.GetString("ce-cert-council",
                ("have", have),
                ("need", need),
                ("total", total)),
            depth,
            passed);
        return passed;
    }

    /// <summary>
    /// The departments that have a vote, in a stable order.
    /// </summary>
    private static List<CEWorkDepartmentPrototype> GetDepartments(CECertContext ctx)
    {
        var result = new List<CEWorkDepartmentPrototype>();
        foreach (var work in ctx.Proto.EnumeratePrototypes<CEWorkDepartmentPrototype>())
        {
            foreach (var resident in ctx.Residents)
            {
                if (resident.Job != work.Head.Id && !work.IsStaff(ctx.Proto, resident.Job))
                    continue;

                result.Add(work);
                break;
            }
        }

        result.Sort((a, b) => string.CompareOrdinal(a.ID, b.ID));
        return result;
    }
}

/// <summary>
/// Everyone in the records of the city, the unemployed and the bard included, except those declared dead.
/// The one who is being removed does not count.
/// </summary>
public sealed partial class CESignerGroupResidents : CESignerGroup
{
    /// <summary>
    /// Key of a resident field: that resident is not counted.
    /// </summary>
    [DataField]
    public string? ExcludeField;

    /// <summary>
    /// The governor is not counted.
    /// </summary>
    [DataField]
    public bool ExcludeGovernor;

    [DataField(required: true)]
    public LocId GroupName;

    public override LocId Name => GroupName;

    public override HashSet<uint> GetMembers(CECertContext ctx)
    {
        uint? excluded = null;
        if (ExcludeField != null && ctx.Values.TryGetValue(ExcludeField, out var raw) && uint.TryParse(raw, out var id))
            excluded = id;

        var result = new HashSet<uint>();
        foreach (var resident in ctx.Residents)
        {
            if (resident.Dead || resident.Id == excluded)
                continue;

            if (ExcludeGovernor && resident.Job == CEGovernor.Job.Id)
                continue;

            result.Add(resident.Id);
        }

        return result;
    }
}
