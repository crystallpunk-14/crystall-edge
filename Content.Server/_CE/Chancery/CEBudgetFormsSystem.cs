using Content.Server._CE.Mail;
using Content.Server._CE.Salary;
using Content.Shared._CE.Chancery;
using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Chancery;

/// <summary>
/// What the salaries, salary report and funding forms do once the chancery approves them.
/// </summary>
public sealed partial class CEBudgetFormsSystem : EntitySystem
{
    [Dependency] private CEMailSystem _mail = default!;
    [Dependency] private CESalarySystem _salary = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private StationRecordsSystem _records = default!;

    private static readonly LocId NoDepartment = "ce-chancery-reason-no-department";
    private static readonly LocId BadSalaries = "ce-chancery-reason-bad-salaries";
    private static readonly LocId NotInDepartment = "ce-chancery-reason-not-in-department";
    private static readonly LocId OverBudget = "ce-chancery-reason-over-budget";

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
    private void OnSalaryReport(EntityUid uid, CEChanceryQueueComponent comp, CEFormSalaryReportEvent args)
    {
        if (!TryGetDepartment(args, args.DepartmentField, out var work) || !IsMember(args, work))
            return;

        var members = _salary.GetMembers(args.Station, work);
        var payments = _salary.CalculatePayments(args.Station, work, members);
        var assignedTotal = 0;
        var lines = new List<string>();
        var share = 0;

        foreach (var member in members)
        {
            var (assigned, memberShare) = payments[member.Key.Id];
            assignedTotal += assigned;
            share = memberShare;
            lines.Add($"{member.Name}: {_salary.Pretty(assigned)}");
        }

        var budget = _salary.GetBudget(args.Station, work);
        _mail.TrySendLetter(args.Sender,
            Loc.GetString("ce-salary-report-text",
                ("department", DepartmentName(work)),
                ("budget", _salary.Pretty(budget)),
                ("left", _salary.Pretty(budget - assignedTotal)),
                ("share", _salary.Pretty(share)),
                ("list", string.Join('\n', lines))),
            Loc.GetString("ce-salary-report-title", ("department", DepartmentName(work))));
    }

    [SubscribeLocalEvent]
    private void OnFunding(EntityUid uid, CEChanceryQueueComponent comp, CEFormFundingEvent args)
    {
        if (!TryGetDepartment(args, args.DepartmentField, out var work) || !IsMember(args, work))
            return;

        var peak = Math.Max(_salary.GetPeak(args.Station), 0);
        _mail.TrySendLetter(args.Sender,
            Loc.GetString("ce-salary-funding-text",
                ("department", DepartmentName(work)),
                ("budget", _salary.Pretty(_salary.GetBudget(args.Station, work))),
                ("base", _salary.Pretty(work.BaseBudget)),
                ("perPlayer", _salary.Pretty(work.BudgetPerPeak)),
                ("peak", peak)),
            Loc.GetString("ce-salary-funding-title", ("department", DepartmentName(work))));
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

    /// <summary>
    /// Whoever sent the form belongs to the department, the head too.
    /// </summary>
    private bool IsMember(CEFormEvent args, CEWorkDepartmentPrototype work)
    {
        if (_records.TryGetRecord<GeneralStationRecord>(args.Sender, out var record) &&
            (record.JobPrototype == work.Head.Id || work.IsStaff(_proto, record.JobPrototype)))
        {
            return true;
        }

        args.Reject(NotInDepartment);
        return false;
    }

    private string DepartmentName(CEWorkDepartmentPrototype work)
    {
        return Loc.GetString(_proto.Index(work.Department).Name);
    }
}
