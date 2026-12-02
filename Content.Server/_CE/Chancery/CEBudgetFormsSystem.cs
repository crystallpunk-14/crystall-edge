using Content.Server._CE.Salary;
using Content.Shared._CE.Chancery;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Chancery;

/// <summary>
/// What the salaries form does once the chancery approves it.
/// </summary>
public sealed partial class CEBudgetFormsSystem : EntitySystem
{
    [Dependency] private CESalarySystem _salary = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    private static readonly LocId NoDepartment = "ce-chancery-reason-no-department";
    private static readonly LocId BadSalaries = "ce-chancery-reason-bad-salaries";
    private static readonly LocId NotInDepartment = "ce-chancery-reason-not-in-department";
    private static readonly LocId OverBudget = "ce-chancery-reason-over-budget";
    private static readonly LocId BadFunding = "ce-chancery-reason-bad-funding";
    private static readonly LocId OverFunding = "ce-chancery-reason-over-funding";

    [SubscribeLocalEvent]
    private void OnSalaries(EntityUid uid, CEChanceryQueueComponent comp, CEFormSalariesEvent args)
    {
        if (!TryGetDepartment(args, args.DepartmentField, out var work))
            return;

        if (!args.Values.TryGetValue(args.SalariesField, out var raw) ||
            !CEFormFieldSalaries.TryParse(raw, out var salaries))
        {
            args.Reject(BadSalaries);
            return;
        }

        var members = _salary.GetMembers(args.Station, work);
        var ids = new HashSet<uint>();
        foreach (var member in members)
        {
            ids.Add(member.Key.Id);
        }

        var total = 0;
        foreach (var (id, sum) in salaries)
        {
            if (!ids.Contains(id))
            {
                args.Reject(NotInDepartment);
                return;
            }

            total += sum;
        }

        if (total > _salary.GetBudget(args.Station, work))
        {
            args.Reject(OverBudget);
            return;
        }

        foreach (var member in members)
        {
            salaries.TryGetValue(member.Key.Id, out var sum);
            _salary.SetAssigned(member.Mind, work, sum);
        }
    }

    [SubscribeLocalEvent]
    private void OnFunding(EntityUid uid, CEChanceryQueueComponent comp, CEFormFundingEvent args)
    {
        if (!args.Values.TryGetValue(args.FundingField, out var raw) ||
            !CEFormFieldFunding.TryParse(raw, out var lines))
        {
            args.Reject(BadFunding);
            return;
        }

        var total = 0;
        foreach (var (line, sum) in lines)
        {
            if (line != CEFormFieldFunding.GovernorLine && !_proto.HasIndex<CEWorkDepartmentPrototype>(line))
            {
                args.Reject(BadFunding);
                return;
            }

            total += sum;
        }

        // Without a governor there is no line for them.
        if (lines.GetValueOrDefault(CEFormFieldFunding.GovernorLine) > 0 && !_salary.HasGovernor(args.Station))
        {
            args.Reject(BadFunding);
            return;
        }

        if (total > _salary.GetTotal(args.Station))
        {
            args.Reject(OverFunding);
            return;
        }

        _salary.SetFunding(args.Station, lines);
    }

    private bool TryGetDepartment(CEFormEvent args, string field, out CEWorkDepartmentPrototype work)
    {
        work = default!;
        if (!args.Values.TryGetValue(field, out var id) || !_proto.TryIndex<CEWorkDepartmentPrototype>(id, out var found))
        {
            args.Reject(NoDepartment);
            return false;
        }

        work = found;
        return true;
    }

    private string DepartmentName(CEWorkDepartmentPrototype work)
    {
        return Loc.GetString(_proto.Index(work.Department).Name);
    }
}
