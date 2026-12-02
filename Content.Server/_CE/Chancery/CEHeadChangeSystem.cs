using Content.Server._CE.CrewManifest;
using Content.Server._CE.Jobs;
using Content.Shared._CE.Chancery;
using Content.Shared.Roles;
using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Chancery;

/// <summary>
/// What the forms of a change of the head do once the chancery approves them: only the jobs of the characters change.
/// Every check is made before the first change, so a refused form leaves everything as it was.
/// </summary>
public sealed partial class CEHeadChangeSystem : EntitySystem
{
    [Dependency] private CECrewManifestSystem _manifest = default!;
    [Dependency] private CEJobChangeSystem _jobChange = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private StationRecordsSystem _records = default!;

    private static readonly ProtoId<JobPrototype> Unemployed = "CETownfolk";

    private static readonly LocId NoResident = "ce-chancery-reason-no-resident";
    private static readonly LocId NotHead = "ce-chancery-reason-not-head";
    private static readonly LocId HeadChanged = "ce-chancery-reason-head-changed";
    private static readonly LocId SameResident = "ce-chancery-reason-same-resident";
    private static readonly LocId NotHeadJob = "ce-chancery-reason-not-head-job";
    private static readonly LocId NotVacant = "ce-chancery-reason-not-vacant";
    private static readonly LocId ChangeFailed = "ce-chancery-reason-job-change-failed";

    [SubscribeLocalEvent]
    private void OnOverthrow(EntityUid uid, CEChanceryQueueComponent comp, CEFormOverthrowEvent args)
    {
        // The head is checked as they are at dawn: if the place has changed hands since the paper was written, it is refused.
        if (!TryGetResident(args, args.HeadField, out var head, out var headMind, out var headJob) ||
            !CEWorkDepartmentPrototype.TryFindByJob(_proto, headJob, out var work) ||
            work.Head.Id != headJob)
        {
            args.Reject(HeadChanged);
            return;
        }

        if (!TryGetSuccessor(args, args.SuccessorField, head, out var successor, out var successorMind, out var successorJob))
            return;

        Replace(args, work, head, headMind, headJob, successor, successorMind, successorJob);
    }

    [SubscribeLocalEvent]
    private void OnAppoint(EntityUid uid, CEChanceryQueueComponent comp, CEFormAppointHeadEvent args)
    {
        args.Values.TryGetValue(args.JobField, out var headJob);
        if (!CEWorkDepartmentPrototype.TryFindByJob(_proto, headJob, out var work) || work.Head.Id != headJob)
        {
            args.Reject(NotHeadJob);
            return;
        }

        // Only an empty place is filled by this form: a sitting head is removed by the other forms.
        foreach (var (_, record) in _records.GetRecordsOfType<GeneralStationRecord>(args.Station))
        {
            if (record.JobPrototype == headJob)
            {
                args.Reject(NotVacant);
                return;
            }
        }

        if (!TryGetResident(args, args.CandidateField, out var candidate, out var candidateMind, out var candidateJob))
            return;

        if (!_jobChange.TryChangeJob(candidateMind, headJob!, out _))
        {
            args.Reject(ChangeFailed);
            return;
        }

        args.AddRecipient(candidate);
        AddHeadsOfJob(args, candidateJob);
        AddHeads(args, work);
    }

    [SubscribeLocalEvent]
    private void OnTransfer(EntityUid uid, CEChanceryQueueComponent comp, CEFormTransferEvent args)
    {
        // Only a sitting head can hand the place over.
        if (!TryGetResident(args, args.Sender, out var mind, out var job) ||
            !CEWorkDepartmentPrototype.TryFindByJob(_proto, job, out var work) ||
            work.Head.Id != job)
        {
            args.Reject(NotHead);
            return;
        }

        if (!TryGetSuccessor(args, args.SuccessorField, args.Sender, out var successor, out var successorMind, out var successorJob))
            return;

        if (successor == null)
        {
            args.Reject(NoResident);
            return;
        }

        Replace(args, work, args.Sender, mind, job, successor, successorMind, successorJob);
    }

    /// <summary>
    /// Makes the removed head unemployed and, if there is one, the successor into the place. The checks were made already.
    /// </summary>
    private void Replace(CEFormEvent args,
        CEWorkDepartmentPrototype work,
        StationRecordKey head,
        EntityUid headMind,
        string? headJob,
        StationRecordKey? successor,
        EntityUid successorMind,
        string? successorJob)
    {
        if (!_jobChange.TryChangeJob(headMind, Unemployed, out _))
        {
            args.Reject(ChangeFailed);
            return;
        }

        if (successor != null && !_jobChange.TryChangeJob(successorMind, work.Head, out _))
        {
            // The place must not stay half changed: the old head gets it back.
            _jobChange.TryChangeJob(headMind, headJob!, out _);
            args.Reject(ChangeFailed);
            return;
        }

        args.AddRecipient(head);
        if (successor is { } key)
        {
            args.AddRecipient(key);
            AddHeadsOfJob(args, successorJob);
        }

        AddHeads(args, work);
    }

    /// <summary>
    /// The named successor, who may be missing: then the result is true and <paramref name="successor"/> is null.
    /// </summary>
    private bool TryGetSuccessor(CEFormEvent args,
        string field,
        StationRecordKey head,
        out StationRecordKey? successor,
        out EntityUid mind,
        out string? job)
    {
        successor = null;
        mind = default;
        job = null;

        if (!args.Values.TryGetValue(field, out var raw) || string.IsNullOrEmpty(raw))
            return true;

        if (!TryGetResident(args, field, out var found, out mind, out job))
            return false;

        if (found.Equals(head))
        {
            args.Reject(SameResident);
            return false;
        }

        successor = found;
        return true;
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
        return TryGetResident(args, resident, out mind, out job);
    }

    private bool TryGetResident(CEFormEvent args, StationRecordKey key, out EntityUid mind, out string? job)
    {
        mind = default;
        job = null;

        if (!_records.TryGetRecord<GeneralStationRecord>(key, out var record) ||
            !_manifest.TryGetMindByRecord(key, out var found))
        {
            args.Reject(NoResident);
            return false;
        }

        mind = found.Value;
        job = record.JobPrototype;
        return true;
    }

    private void AddHeadsOfJob(CEFormEvent args, string? job)
    {
        if (CEWorkDepartmentPrototype.TryFindByJob(_proto, job, out var work))
            AddHeads(args, work);
    }

    /// <summary>
    /// The head of a department learns that its leadership changed.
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
