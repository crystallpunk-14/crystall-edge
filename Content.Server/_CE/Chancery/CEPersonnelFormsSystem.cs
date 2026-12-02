using Content.Server._CE.CrewManifest;
using Content.Server._CE.Jobs;
using Content.Server._CE.Salary;
using Content.Shared._CE.Chancery;
using Content.Shared.Roles;
using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Chancery;

/// <summary>
/// What the hire, fire and leave forms do once the chancery approves them. Only the job of the character changes:
/// items and keys stay with whoever holds them.
/// </summary>
public sealed partial class CEPersonnelFormsSystem : EntitySystem
{
    [Dependency] private CECrewManifestSystem _manifest = default!;
    [Dependency] private CEJobChangeSystem _jobChange = default!;
    [Dependency] private CESalarySystem _salary = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private StationRecordsSystem _records = default!;

    private static readonly ProtoId<JobPrototype> Unemployed = "CETownfolk";

    private static readonly LocId NoResident = "ce-chancery-reason-no-resident";
    private static readonly LocId NotHirable = "ce-chancery-reason-not-hirable";
    private static readonly LocId IsHead = "ce-chancery-reason-is-head";
    private static readonly LocId IsGovernor = "ce-chancery-reason-is-governor";
    private static readonly LocId NotInDepartment = "ce-chancery-reason-not-in-department";
    private static readonly LocId AlreadyHolds = "ce-chancery-reason-already-holds";
    private static readonly LocId ChangeFailed = "ce-chancery-reason-job-change-failed";
    private static readonly LocId OverBudget = "ce-chancery-reason-over-budget";

    [SubscribeLocalEvent]
    private void OnHire(EntityUid uid, CEChanceryQueueComponent comp, CEFormHireEvent args)
    {
        if (!TryGetResident(args, args.ResidentField, out var resident, out var mind, out var oldJob))
            return;

        args.Values.TryGetValue(args.JobField, out var newJob);
        if (!CEWorkDepartmentPrototype.TryFindByJob(_proto, newJob, out var newWork) || !newWork.IsStaff(_proto, newJob))
        {
            args.Reject(NotHirable);
            return;
        }

        // The head is not hired or moved by this form.
        if (IsHeadJob(oldJob))
        {
            args.Reject(IsHead);
            return;
        }

        // The governor leaves the place only by the forms of the governor.
        if (oldJob == CEGovernor.Job.Id)
        {
            args.Reject(IsGovernor);
            return;
        }

        if (oldJob == newJob)
        {
            args.Reject(AlreadyHolds);
            return;
        }

        // The salary of the hired comes out of the budget of the new department, with what the others are assigned.
        var salary = 0;
        if (args.Values.TryGetValue(args.SalaryField, out var rawSalary) && !string.IsNullOrEmpty(rawSalary))
            int.TryParse(rawSalary, out salary);

        var assigned = salary;
        foreach (var member in _salary.GetMembers(args.Station, newWork))
        {
            if (member.Mind != mind)
                assigned += _salary.GetAssigned(member.Mind, newWork);
        }

        if (assigned > _salary.GetBudget(args.Station, newWork))
        {
            args.Reject(OverBudget);
            return;
        }

        if (!_jobChange.TryChangeJob(mind, newJob!, out _))
        {
            args.Reject(ChangeFailed);
            return;
        }

        _salary.SetAssigned(mind, newWork, salary);

        args.AddRecipient(resident);
        AddHeads(args, newWork);
        AddHeadsOfJob(args, oldJob);
    }

    [SubscribeLocalEvent]
    private void OnFire(EntityUid uid, CEChanceryQueueComponent comp, CEFormFireEvent args)
    {
        if (!TryGetResident(args, args.ResidentField, out var resident, out var mind, out var oldJob))
            return;

        if (!CEWorkDepartmentPrototype.TryFindByJob(_proto, oldJob, out var work))
        {
            args.Reject(NotInDepartment);
            return;
        }

        if (!work.IsStaff(_proto, oldJob))
        {
            args.Reject(IsHead);
            return;
        }

        if (!_jobChange.TryChangeJob(mind, Unemployed, out _))
        {
            args.Reject(ChangeFailed);
            return;
        }

        args.AddRecipient(resident);
        AddHeads(args, work);
    }

    [SubscribeLocalEvent]
    private void OnLeave(EntityUid uid, CEChanceryQueueComponent comp, CEFormLeaveEvent args)
    {
        if (!_records.TryGetRecord<GeneralStationRecord>(args.Sender, out var record) ||
            !_manifest.TryGetMindByRecord(args.Sender, out var mind))
        {
            args.Reject(NoResident);
            return;
        }

        // The governor has no department, and no head to tell.
        if (record.JobPrototype == CEGovernor.Job.Id)
        {
            if (!_jobChange.TryChangeJob(mind.Value, Unemployed, out _))
            {
                args.Reject(ChangeFailed);
                return;
            }

            args.AddNews("ce-news-governor-left", ("name", record.Name));
            return;
        }

        if (!CEWorkDepartmentPrototype.TryFindByJob(_proto, record.JobPrototype, out var work))
        {
            args.Reject(NotInDepartment);
            return;
        }

        if (!_jobChange.TryChangeJob(mind.Value, Unemployed, out _))
        {
            args.Reject(ChangeFailed);
            return;
        }

        // The head who leaves does not write to themselves: the sender gets the answer anyway.
        AddHeads(args, work);

        // The city hears only of the leaving of a head, not of the staff.
        if (work.Head.Id == record.JobPrototype)
        {
            args.AddNews("ce-news-head-left",
                ("name", record.Name),
                ("department", Loc.GetString(_proto.Index(work.Department).Name)));
        }
    }

    private bool TryGetResident(CEFormEvent args,
        string field,
        out StationRecordKey resident,
        out EntityUid mind,
        out string? job)
    {
        resident = default;
        mind = default;
        job = null;

        if (!args.Values.TryGetValue(field, out var raw) || !uint.TryParse(raw, out var id))
        {
            args.Reject(NoResident);
            return false;
        }

        resident = new StationRecordKey(id, args.Station);
        if (!_records.TryGetRecord<GeneralStationRecord>(resident, out var record) ||
            !_manifest.TryGetMindByRecord(resident, out var found))
        {
            args.Reject(NoResident);
            return false;
        }

        mind = found.Value;
        job = record.JobPrototype;
        return true;
    }

    private bool IsHeadJob(string? job)
    {
        return CEWorkDepartmentPrototype.TryFindByJob(_proto, job, out var work) && work.Head.Id == job;
    }

    private void AddHeadsOfJob(CEFormEvent args, string? job)
    {
        if (CEWorkDepartmentPrototype.TryFindByJob(_proto, job, out var work))
            AddHeads(args, work);
    }

    /// <summary>
    /// The head of a department learns that its staff changed.
    /// </summary>
    private void AddHeads(CEFormEvent args, CEWorkDepartmentPrototype work)
    {
        foreach (var (id, record) in _records.GetRecordsOfType<GeneralStationRecord>(args.Station))
        {
            if (record.JobPrototype == work.Head.Id)
                args.AddRecipient(new StationRecordKey(id, args.Station));
        }
    }
}
