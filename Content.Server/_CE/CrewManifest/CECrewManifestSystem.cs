using System.Diagnostics.CodeAnalysis;
using Content.Server.Mind;
using Content.Shared._CE.Chancery;
using Content.Shared.Forensics.Components;
using Content.Shared.GameTicking;
using Content.Shared.Inventory;
using Content.Shared.Roles;
using Content.Shared.Station.Components;
using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Components;
using Content.Shared.StationRecords.Systems;

namespace Content.Server._CE.CrewManifest;

/// <summary>
///     CE characters don't carry ID cards, so the vanilla station record creation
///     (which requires one) never runs and the crew manifest stays empty.
///     This creates the record straight from the job the player spawned as instead.
/// </summary>
public sealed partial class CECrewManifestSystem : EntitySystem
{
    [Dependency] private StationRecordsSystem _stationRecords = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private MindSystem _mind = default!;

    [SubscribeLocalEvent]
    private void OnPlayerSpawnComplete(PlayerSpawnCompleteEvent ev)
    {
        if (string.IsNullOrEmpty(ev.JobId) || !ProtoMan.TryIndex<JobPrototype>(ev.JobId, out var job))
            return;

        if (!TryComp<StationRecordsComponent>(ev.Station, out var records))
            return;

        _inventory.TryGetSlotEntity(ev.Mob, "id", out var idUid);
        TryComp<FingerprintComponent>(ev.Mob, out var fingerprint);
        TryComp<DnaComponent>(ev.Mob, out var dna);

        _stationRecords.CreateGeneralRecord(
            (ev.Station, records),
            idUid,
            ev.Profile.Name,
            ev.Profile.Age,
            ev.Profile.Species,
            ev.Profile.Gender,
            ev.JobId,
            fingerprint?.Fingerprint,
            dna?.DNA,
            ev.Profile);

        if (_stationRecords.GetRecordByName((ev.Station, records), ev.Profile.Name) is not { } id)
            return;

        var key = new StationRecordKey(id, ev.Station);

        // A respawn under the same name reuses the old record, which still holds the old job.
        SetRecordJob(key, job);

        if (_mind.TryGetMind(ev.Mob, out var mindId, out _))
            AssignRecord(mindId, key);
    }

    /// <summary>
    ///     Links the record to the character owning this mind. A record belongs to one character at a time,
    ///     so earlier characters of the same name lose it.
    /// </summary>
    private void AssignRecord(EntityUid mindId, StationRecordKey key)
    {
        var query = EntityQueryEnumerator<CECharacterRecordComponent>();
        while (query.MoveNext(out var oldMind, out var oldRecord))
        {
            if (oldMind == mindId || !oldRecord.Record.Equals(key))
                continue;

            RemCompDeferred(oldMind, oldRecord);

            var reassigned = new CECharacterRecordReassignedEvent(oldMind, mindId);
            RaiseLocalEvent(ref reassigned);
        }

        EnsureComp<CECharacterRecordComponent>(mindId).Record = key;
    }

    /// <summary>
    ///     The manifest record of the character owning this mind, if it still exists.
    /// </summary>
    public bool TryGetCharacterRecord(EntityUid mindId, [NotNullWhen(true)] out StationRecordKey? key)
    {
        key = null;
        if (!TryComp<CECharacterRecordComponent>(mindId, out var comp) ||
            TerminatingOrDeleted(comp.Record.OriginStation) ||
            !_stationRecords.TryGetRecord<GeneralStationRecord>(comp.Record, out _))
        {
            return false;
        }

        key = comp.Record;
        return true;
    }

    /// <summary>
    ///     The mind of the character who owns a manifest record, if there is one.
    /// </summary>
    public bool TryGetMindByRecord(StationRecordKey key, [NotNullWhen(true)] out EntityUid? mindId)
    {
        mindId = null;
        var query = EntityQueryEnumerator<CECharacterRecordComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!comp.Record.Equals(key))
                continue;

            mindId = uid;
            return true;
        }

        return false;
    }

    /// <summary>
    ///     Every manifest record whose character was declared dead by the chancery, in one pass.
    /// </summary>
    public HashSet<StationRecordKey> GetDeclaredDeadRecords()
    {
        var result = new HashSet<StationRecordKey>();
        var query = EntityQueryEnumerator<CECharacterRecordComponent, CEDeclaredDeadComponent>();
        while (query.MoveNext(out _, out var record, out _))
        {
            result.Add(record.Record);
        }

        return result;
    }

    /// <summary>
    ///     Whether the character owning a manifest record was declared dead by the chancery.
    /// </summary>
    public bool IsDeclaredDead(StationRecordKey key)
    {
        return TryGetMindByRecord(key, out var mind) && HasComp<CEDeclaredDeadComponent>(mind);
    }

    /// <summary>
    ///     Makes the record show "dead" instead of the job title.
    /// </summary>
    public void SetRecordDead(StationRecordKey key)
    {
        if (!_stationRecords.TryGetRecord<GeneralStationRecord>(key, out var record))
            return;

        record.JobTitle = Loc.GetString("ce-resident-dead-title");
        _stationRecords.Synchronize(key);
    }

    /// <summary>
    ///     Rewrites the job shown by a manifest record.
    /// </summary>
    public void SetRecordJob(StationRecordKey key, JobPrototype job)
    {
        if (!_stationRecords.TryGetRecord<GeneralStationRecord>(key, out var record))
            return;

        var jobWeights = CompOrNull<StationDataComponent>(key.OriginStation)?.JobWeights;

        record.JobPrototype = job.ID;
        record.JobTitle = job.LocalizedName;
        record.JobIcon = job.Icon;
        record.DisplayPriority = JobUIComparer.TryCreate(ProtoMan, jobWeights, out var comparer)
            ? comparer.GetWeight(job) ?? 0
            : 0;

        _stationRecords.Synchronize(key);
    }
}

/// <summary>
///     Raised when a city record passes from one character to another.
/// </summary>
[ByRefEvent]
public readonly record struct CECharacterRecordReassignedEvent(EntityUid OldMind, EntityUid NewMind);
