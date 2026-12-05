using Content.Server._CE.CrewManifest;
using Content.Server._CE.DayCycle;
using Content.Server._CE.Jobs;
using Content.Server._CE.Mail;
using Content.Shared._CE.Chancery;
using Content.Shared.Roles;
using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Chancery;

/// <summary>
/// What the death certificate and its cancellation do. The status lives on the mind of the character,
/// the chancery never checks whether the body is really dead.
/// </summary>
public sealed partial class CEDeathCertificateSystem : EntitySystem
{
    [Dependency] private CECrewManifestSystem _manifest = default!;
    [Dependency] private CEDayCounterSystem _dayCounter = default!;
    [Dependency] private CEJobChangeSystem _jobChange = default!;
    [Dependency] private CEMailSystem _mail = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private StationRecordsSystem _records = default!;

    private static readonly ProtoId<JobPrototype> Unemployed = "CETownfolk";

    private static readonly LocId NoResident = "ce-chancery-reason-no-resident";
    private static readonly LocId ChangeFailed = "ce-chancery-reason-job-change-failed";
    private static readonly LocId NotDead = "ce-chancery-reason-not-dead";

    private static readonly LocId DeadLetterTitle = "ce-chancery-dead-letter-title";
    private static readonly LocId DeadLetterText = "ce-chancery-dead-letter-text";

    [SubscribeLocalEvent]
    private void OnDeath(EntityUid uid, CEChanceryQueueComponent comp, CEFormDeathEvent args)
    {
        if (!args.Values.TryGetValue(args.ResidentField, out var raw) || !uint.TryParse(raw, out var id))
        {
            args.Reject(NoResident);
            return;
        }

        var resident = new StationRecordKey(id, args.Station);
        if (!_records.TryGetRecord<GeneralStationRecord>(resident, out var record) ||
            !_manifest.TryGetMindByRecord(resident, out var mind))
        {
            args.Reject(NoResident);
            return;
        }

        var oldJob = record.JobPrototype;
        if (oldJob != Unemployed.Id && !_jobChange.TryChangeJob(mind.Value, Unemployed, out _))
        {
            args.Reject(ChangeFailed);
            return;
        }

        EnsureComp<CEDeclaredDeadComponent>(mind.Value);
        _manifest.SetRecordDead(resident);

        if (oldJob == CEGovernor.Job.Id)
            args.AddNews("ce-news-governor-dead", ("name", record.Name));

        // The department the person worked in learns that its place is empty.
        if (CEWorkDepartmentPrototype.TryFindByJob(_proto, oldJob, out var work))
        {
            // The city hears only of the death of a head, not of the staff.
            if (work.Head.Id == oldJob)
            {
                args.AddNews("ce-news-head-dead",
                    ("name", record.Name),
                    ("department", Loc.GetString(_proto.Index(work.Department).Name)));
            }

            foreach (var (headId, headRecord) in _records.GetRecordsOfType<GeneralStationRecord>(args.Station))
            {
                if (headRecord.JobPrototype == work.Head.Id)
                    args.AddRecipient(new StationRecordKey(headId, args.Station));
            }
        }

        // The declared dead gets their own letter, not the one the others read.
        _mail.TrySendLetter(resident, Loc.GetString(DeadLetterText, ("name", record.Name), ("date", _dayCounter.GetDateText())), Loc.GetString(DeadLetterTitle));
    }

    [SubscribeLocalEvent]
    private void OnRevoke(EntityUid uid, CEChanceryQueueComponent comp, CEFormRevokeDeathEvent args)
    {
        if (!_manifest.TryGetMindByRecord(args.Sender, out var mind))
        {
            args.Reject(NoResident);
            return;
        }

        if (!HasComp<CEDeclaredDeadComponent>(mind))
        {
            args.Reject(NotDead);
            return;
        }

        RemComp<CEDeclaredDeadComponent>(mind.Value);

        // The record of a declared dead already holds the unemployed job, only its title changed.
        _manifest.SetRecordJob(args.Sender, _proto.Index(Unemployed));
    }
}
