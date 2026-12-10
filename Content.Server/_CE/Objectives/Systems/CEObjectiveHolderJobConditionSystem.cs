using Content.Server._CE.Jobs;
using Content.Server._CE.Objectives.Components;
using Content.Shared._CE.Objectives.Components;
using Content.Shared.Roles.Jobs;

namespace Content.Server._CE.Objectives.Systems;

/// <summary>
/// Handles progress for <see cref="CEObjectiveHolderJobConditionComponent"/>. Only the job itself counts:
/// being dead or gone from the round doesn't take it away.
/// </summary>
public sealed partial class CEObjectiveHolderJobConditionSystem : EntitySystem
{
    [Dependency] private CEObjectiveSystem _objectives = default!;
    [Dependency] private SharedJobSystem _job = default!;

    [SubscribeLocalEvent]
    private void OnInitialize(Entity<CEObjectiveHolderJobConditionComponent> ent, ref CEInitializeObjectiveEvent args)
    {
        ent.Comp.Holder = args.Holder;
    }

    [SubscribeLocalEvent]
    private void OnGetProgress(Entity<CEObjectiveHolderJobConditionComponent> ent, ref CEGetObjectiveProgressEvent args)
    {
        args.Progress = ent.Comp.Holder is { } holder &&
                        _job.MindTryGetJobId(holder, out var job) &&
                        job == ent.Comp.Job
            ? 1f
            : 0f;
    }

    [SubscribeLocalEvent]
    private void OnJobChanged(ref CEJobChangedEvent args)
    {
        var query = EntityQueryEnumerator<CEObjectiveHolderJobConditionComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.Holder == args.Mind)
                _objectives.RefreshObjectiveProgress(uid);
        }
    }
}
