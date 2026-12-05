using System.Diagnostics.CodeAnalysis;
using Content.Server._CE.CrewManifest;
using Content.Server.Players.PlayTimeTracking;
using Content.Server.Roles;
using Content.Server.Station.Components;
using Content.Server.Station.Systems;
using Content.Shared._CE.Character;
using Content.Shared._CE.RoundPortal;
using Content.Shared.GameTicking;
using Content.Shared.Mind;
using Content.Shared.Roles;
using Content.Shared.Roles.Jobs;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Jobs;

/// <summary>
/// The single place that changes a character's job mid-round. Only records change: items, keys, skills
/// and secret roles stay as they were.
/// </summary>
public sealed partial class CEJobChangeSystem : EntitySystem
{
    [Dependency] private ISharedPlayerManager _player = default!;
    [Dependency] private CECrewManifestSystem _manifest = default!;
    [Dependency] private PlayTimeTrackingSystem _playTime = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private RoleSystem _roles = default!;
    [Dependency] private SharedJobSystem _jobs = default!;
    [Dependency] private StationJobsSystem _stationJobs = default!;

    /// <summary>
    /// Changes the job of a character and raises <see cref="CEJobChangedEvent"/>. The player isn't told anything.
    /// </summary>
    /// <param name="mind">The character's own mind, which isn't the player's current one while in a ghost role.</param>
    /// <param name="newJob">The job to switch to. Free slots don't limit it.</param>
    /// <param name="error">Why the job was not changed.</param>
    public bool TryChangeJob(Entity<MindComponent?> mind,
        ProtoId<JobPrototype> newJob,
        [NotNullWhen(false)] out string? error)
    {
        if (!Resolve(mind, ref mind.Comp, false) || !HasComp<CECharacterComponent>(mind))
        {
            error = "Not a character's mind.";
            return false;
        }

        if (HasComp<CERoundLeavedComponent>(mind))
        {
            error = "The character has left the round.";
            return false;
        }

        if (!ProtoMan.Resolve(newJob, out var job))
        {
            error = $"Unknown job '{newJob}'.";
            return false;
        }

        _jobs.MindTryGetJobId(mind.Owner, out var oldJob);
        if (oldJob == newJob)
        {
            error = $"The character already has the job '{newJob}'.";
            return false;
        }

        _roles.MindAddJobRole(mind, mind.Comp, silent: true, jobPrototype: newJob);

        if (_manifest.TryGetCharacterRecord(mind, out var record))
        {
            MoveJobSlot(record.Value.OriginStation, mind.Owner, newJob);
            _manifest.SetRecordJob(record.Value, job);
        }

        // Rewriting the job role raises no role event, so nothing else would refresh the trackers.
        if (_player.TryGetSessionById(mind.Comp.UserId, out var session))
            _playTime.PlayerRolesChanged(session);

        var ev = new CEJobChangedEvent(mind, oldJob, newJob);
        RaiseLocalEvent(ref ev);

        error = null;
        return true;
    }

    /// <summary>
    /// Gives the job slot of the character back to the station. Does nothing if it occupies none.
    /// </summary>
    public void ReleaseJobSlot(EntityUid mindId)
    {
        if (!TryComp<CEJobSlotComponent>(mindId, out var slot))
            return;

        if (HasComp<StationJobsComponent>(slot.Station))
            _stationJobs.TryAdjustJobSlot(slot.Station, slot.Job, 1);

        RemComp(mindId, slot);
    }

    // The station counts job slots by player, who may have several characters in a round, so the slot
    // is handed over to the character as soon as it joins.
    [SubscribeLocalEvent]
    private void OnPlayerSpawnComplete(PlayerSpawnCompleteEvent ev)
    {
        if (ev.JobId is not { } job ||
            !_mind.TryGetMind(ev.Mob, out var mindId, out _) ||
            !_stationJobs.TryRemovePlayerJob(ev.Station, ev.Player.UserId, job))
            return;

        SetJobSlot(mindId, ev.Station, job);
    }

    private void MoveJobSlot(EntityUid station, EntityUid mindId, ProtoId<JobPrototype> newJob)
    {
        ReleaseJobSlot(mindId);

        // Fails when there is no free slot.
        if (HasComp<StationJobsComponent>(station) && _stationJobs.TryAdjustJobSlot(station, newJob, -1))
            SetJobSlot(mindId, station, newJob);
    }

    private void SetJobSlot(EntityUid mindId, EntityUid station, ProtoId<JobPrototype> job)
    {
        var slot = EnsureComp<CEJobSlotComponent>(mindId);
        slot.Station = station;
        slot.Job = job;
    }
}

/// <summary>
/// Broadcast after a character's job was changed mid-round.
/// </summary>
[ByRefEvent]
public readonly record struct CEJobChangedEvent(
    EntityUid Mind,
    ProtoId<JobPrototype>? OldJob,
    ProtoId<JobPrototype> NewJob);
