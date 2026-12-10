using Content.Server._CE.Jobs;
using Content.Server._CE.Objectives.Components;
using Content.Shared._CE.Character;
using Content.Shared._CE.Objectives.Components;
using Content.Shared.GameTicking;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Roles.Jobs;

namespace Content.Server._CE.Objectives.Systems;

/// <summary>
/// Handles progress for <see cref="CEObjectiveJobVacantConditionComponent"/> - how close every holder
/// of the job is to being out of play. A job nobody holds counts as fully done.
/// </summary>
public sealed partial class CEObjectiveJobVacantConditionSystem : EntitySystem
{
    [Dependency] private CEObjectiveSystem _objectives = default!;
    [Dependency] private SharedJobSystem _job = default!;

    [SubscribeLocalEvent]
    private void OnGetProgress(Entity<CEObjectiveJobVacantConditionComponent> ent, ref CEGetObjectiveProgressEvent args)
    {
        var progress = 1f;
        var query = EntityQueryEnumerator<CECharacterComponent, MindComponent>();
        while (query.MoveNext(out var uid, out var character, out _))
        {
            if (!_job.MindTryGetJobId(uid, out var job) || job != ent.Comp.Job)
                continue;

            // No body means someone else took it over, so this holder is out of play.
            if (character.Body is { } body)
                progress = MathF.Min(progress, _objectives.GetEliminationProgress(body));
        }

        args.Progress = progress;
    }

    [SubscribeLocalEvent]
    private void OnJobChanged(ref CEJobChangedEvent args)
    {
        RefreshAll();
    }

    // The character of a late joiner appears only here, with the job already on its mind.
    [SubscribeLocalEvent(after: [typeof(CECharacterSystem)])]
    private void OnPlayerSpawnComplete(PlayerSpawnCompleteEvent args)
    {
        RefreshAll();
    }

    [SubscribeLocalEvent]
    private void OnMobStateChanged(MobStateChangedEvent args)
    {
        RefreshAll();
    }

    [SubscribeLocalEvent]
    private void OnBodyStateChanged(ref CEBodyStateChangedEvent args)
    {
        RefreshAll();
    }

    private void RefreshAll()
    {
        var query = EntityQueryEnumerator<CEObjectiveJobVacantConditionComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            _objectives.RefreshObjectiveProgress(uid);
        }
    }
}
