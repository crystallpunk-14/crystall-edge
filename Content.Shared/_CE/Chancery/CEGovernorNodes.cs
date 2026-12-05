namespace Content.Shared._CE.Chancery;

/// <summary>
/// Passes when the city has, or has not, a governor right now.
/// </summary>
public sealed partial class CECertGovernorPresent : CECertNode
{
    [DataField]
    public bool Present = true;

    protected override CECertView Build(CECertContext ctx)
    {
        var exists = false;
        foreach (var resident in ctx.Residents)
        {
            if (resident.Job != CEGovernor.Job.Id)
                continue;

            exists = true;
            break;
        }

        return CECertView.Condition(Loc.GetString(Present ? "ce-cert-governor-exists" : "ce-cert-governor-absent"),
            exists == Present);
    }
}

/// <summary>
/// Passes when the governor has signed. Never falls back to anybody else.
/// </summary>
public sealed partial class CECertGovernor : CECertNode
{
    protected override CECertView Build(CECertContext ctx)
    {
        var view = new CECertView { Kind = CECertViewKind.Signer, Text = Loc.GetString("ce-cert-governor-signed") };
        foreach (var resident in ctx.Residents)
        {
            if (resident.Job != CEGovernor.Job.Id)
                continue;

            view.People.Add(ctx.Person(resident.Id));
            view.Passed |= ctx.Signed.Contains(resident.Id);
        }

        return view.People.Count > 0 ? view : CECertView.Condition(Loc.GetString("ce-cert-governor-vacant"), false);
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

    protected override CECertView Build(CECertContext ctx)
    {
        var view = new CECertView { Kind = CECertViewKind.Council, Text = Loc.GetString("ce-cert-council") };
        foreach (var work in GetDepartments(ctx))
        {
            var vote = new CECertDepartment { Work = work.ID, Fraction = Fraction }.Describe(ctx);
            view.Children.Add(vote);
            if (vote.Passed)
                view.Have++;
        }

        if (view.Children.Count == 0)
            return CECertView.Condition(Loc.GetString("ce-cert-council-empty"), false);

        view.Need = Math.Max(1, (int) MathF.Ceiling(view.Children.Count * Fraction));
        view.Passed = view.Have >= view.Need;
        return view;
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
