using Content.Server._CE.CrewManifest;
using Content.Server._CE.Jobs;
using Content.Shared._CE.Chancery;
using Content.Shared.Roles;
using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Chancery;

/// <summary>
/// What the forms of a change of the head or of the governor do once the chancery approves them: only the jobs of the
/// characters change. Who may sign for a change is the business of the certification of the form, not of this system.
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
    private static readonly LocId IsGovernor = "ce-chancery-reason-is-governor";
    private static readonly LocId NotHeadJob = "ce-chancery-reason-not-head-job";
    private static readonly LocId NotVacant = "ce-chancery-reason-not-vacant";
    private static readonly LocId GovernorNotVacant = "ce-chancery-reason-governor-not-vacant";
    private static readonly LocId NoGovernor = "ce-chancery-reason-no-governor";
    private static readonly LocId NotGovernor = "ce-chancery-reason-not-governor";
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

        if (Replace(args, work.Head, work, head, headMind, headJob, successor, successorMind, successorJob))
            AddChangeNews(args, work, head, successor, "overthrown");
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

        if (candidateJob == CEGovernor.Job.Id)
        {
            args.Reject(IsGovernor);
            return;
        }

        if (!_jobChange.TryChangeJob(candidateMind, headJob!, out _))
        {
            args.Reject(ChangeFailed);
            return;
        }

        args.AddRecipient(candidate);
        AddHeadsOfJob(args, candidateJob);
        AddHeads(args, work);
        AddHeadMovedNews(args, candidate, candidateJob);
        args.AddNews("ce-news-head-appointed",
            ("name", GetName(candidate)),
            ("department", GetDepartmentName(work)));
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

        if (Replace(args, work.Head, work, args.Sender, mind, job, successor, successorMind, successorJob))
            AddChangeNews(args, work, args.Sender, successor, "transferred");
    }

    [SubscribeLocalEvent]
    private void OnAppointGovernor(EntityUid uid, CEChanceryQueueComponent comp, CEFormAppointGovernorEvent args)
    {
        // Only an empty place is filled by this form: a sitting governor is removed by the other form.
        if (TryFindGovernor(args.Station, out _))
        {
            args.Reject(GovernorNotVacant);
            return;
        }

        if (!TryGetResident(args, args.CandidateField, out var candidate, out var candidateMind, out var candidateJob))
            return;

        if (!_jobChange.TryChangeJob(candidateMind, CEGovernor.Job, out _))
        {
            args.Reject(ChangeFailed);
            return;
        }

        args.AddRecipient(candidate);
        AddHeadsOfJob(args, candidateJob);
        AddHeadMovedNews(args, candidate, candidateJob);
        args.AddNews("ce-news-governor-appointed", ("name", GetName(candidate)));
    }

    [SubscribeLocalEvent]
    private void OnOverthrowGovernor(EntityUid uid, CEChanceryQueueComponent comp, CEFormOverthrowGovernorEvent args)
    {
        // The governor is checked as they are at dawn: if the place has been left since the paper was written, it is refused.
        if (!TryFindGovernor(args.Station, out var governor) ||
            !TryGetResident(args, governor, out var governorMind, out var governorJob))
        {
            args.Reject(NoGovernor);
            return;
        }

        if (!TryGetSuccessor(args, args.SuccessorField, governor, out var successor, out var successorMind, out var successorJob))
            return;

        if (Replace(args, CEGovernor.Job, null, governor, governorMind, governorJob, successor, successorMind, successorJob))
            AddChangeNews(args, null, governor, successor, "overthrown");
    }

    [SubscribeLocalEvent]
    private void OnTransferGovernor(EntityUid uid, CEChanceryQueueComponent comp, CEFormTransferGovernorEvent args)
    {
        // Only the sitting governor can hand the place over.
        if (!TryGetResident(args, args.Sender, out var mind, out var job) || job != CEGovernor.Job.Id)
        {
            args.Reject(NotGovernor);
            return;
        }

        if (!TryGetSuccessor(args, args.SuccessorField, args.Sender, out var successor, out var successorMind, out var successorJob))
            return;

        if (successor == null)
        {
            args.Reject(NoResident);
            return;
        }

        if (Replace(args, CEGovernor.Job, null, args.Sender, mind, job, successor, successorMind, successorJob))
            AddChangeNews(args, null, args.Sender, successor, "transferred");
    }

    /// <summary>
    /// Makes the removed holder of a place unemployed and, if there is one, the successor into the place.
    /// The checks were made already.
    /// </summary>
    /// <returns>Whether the place changed hands.</returns>
    private bool Replace(CEFormEvent args,
        ProtoId<JobPrototype> seat,
        CEWorkDepartmentPrototype? work,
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
            return false;
        }

        if (successor != null && !_jobChange.TryChangeJob(successorMind, seat, out _))
        {
            // The place must not stay half changed: the old head gets it back.
            _jobChange.TryChangeJob(headMind, headJob!, out _);
            args.Reject(ChangeFailed);
            return false;
        }

        args.AddRecipient(head);
        if (successor is { } key)
        {
            args.AddRecipient(key);
            AddHeadsOfJob(args, successorJob);
            AddHeadMovedNews(args, key, successorJob);
        }

        if (work != null)
            AddHeads(args, work);

        return true;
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

        // The governor leaves the place only by the forms of the governor.
        if (job == CEGovernor.Job.Id)
        {
            args.Reject(IsGovernor);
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

    private bool TryFindGovernor(EntityUid station, out StationRecordKey governor)
    {
        foreach (var (id, record) in _records.GetRecordsOfType<GeneralStationRecord>(station))
        {
            if (record.JobPrototype != CEGovernor.Job.Id)
                continue;

            governor = new StationRecordKey(id, station);
            return true;
        }

        governor = default;
        return false;
    }

    /// <summary>
    /// The news of a place that changed hands: a head or the governor is removed or hands the place over.
    /// </summary>
    /// <param name="kind">The end of the key of the text: overthrown or transferred.</param>
    private void AddChangeNews(CEFormEvent args,
        CEWorkDepartmentPrototype? work,
        StationRecordKey oldHolder,
        StationRecordKey? successor,
        string kind)
    {
        var who = work != null ? "head" : "governor";
        var vacant = successor == null && kind == "overthrown" ? "-vacant" : string.Empty;
        args.AddNews($"ce-news-{who}-{kind}{vacant}",
            ("name", GetName(oldHolder)),
            ("successor", successor is { } key ? GetName(key) : string.Empty),
            ("department", work != null ? GetDepartmentName(work) : string.Empty));
    }

    /// <summary>
    /// A head who took another place has left their department without a head, the city hears of it.
    /// </summary>
    private void AddHeadMovedNews(CEFormEvent args, StationRecordKey resident, string? oldJob)
    {
        if (!CEWorkDepartmentPrototype.TryFindByJob(_proto, oldJob, out var oldWork) || oldWork.Head.Id != oldJob)
            return;

        args.AddNews("ce-news-head-moved",
            ("name", GetName(resident)),
            ("department", GetDepartmentName(oldWork)));
    }

    private string GetName(StationRecordKey key)
    {
        return _records.TryGetRecord<GeneralStationRecord>(key, out var record) ? record.Name : string.Empty;
    }

    private string GetDepartmentName(CEWorkDepartmentPrototype work)
    {
        return Loc.GetString(_proto.Index(work.Department).Name);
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
