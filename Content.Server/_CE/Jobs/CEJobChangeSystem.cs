using System.Diagnostics.CodeAnalysis;
using Content.Server._CE.CrewManifest;
using Content.Server.Players.PlayTimeTracking;
using Content.Server.Roles;
using Content.Server.Station.Systems;
using Content.Shared._CE.Character;
using Content.Shared._CE.RoundPortal;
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
            MoveJobSlot(record.Value.OriginStation, mind.Comp, oldJob, newJob);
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
    /// A player only holds the slots they really took, so a job taken beyond the limit
    /// never turns into a new free slot later.
    /// </summary>
    private void MoveJobSlot(EntityUid station,
        MindComponent mind,
        ProtoId<JobPrototype>? oldJob,
        ProtoId<JobPrototype> newJob)
    {
        // A ghost role takes UserId away from the character's mind.
        if (mind.OriginalOwnerUserId is not { } userId)
            return;

        if (oldJob is { } old && _stationJobs.TryRemovePlayerJob(station, userId, old))
            _stationJobs.TryAdjustJobSlot(station, old, 1);

        // Does nothing when there is no free slot.
        _stationJobs.TryAssignJob(station, newJob, userId);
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
