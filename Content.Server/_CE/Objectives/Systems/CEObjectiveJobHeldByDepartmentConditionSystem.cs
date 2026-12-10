using Content.Server._CE.Jobs;
using Content.Server._CE.Objectives.Components;
using Content.Server._CE.Roles;
using Content.Server.Roles;
using Content.Shared._CE.Character;
using Content.Shared._CE.Objectives.Components;
using Content.Shared._CE.Roles;
using Content.Shared.GameTicking;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Roles.Jobs;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Objectives.Systems;

/// <summary>
/// Handles progress for <see cref="CEObjectiveJobHeldByDepartmentConditionComponent"/> - the best state
/// among the holders of the job who are members of the department right now: alive = 1, critical = 0.5.
/// Unlike survival objectives, leaving the round doesn't count: the job has to stay occupied.
/// </summary>
public sealed partial class CEObjectiveJobHeldByDepartmentConditionSystem : EntitySystem
{
    [Dependency] private CECharacterSystem _character = default!;
    [Dependency] private CEObjectiveSystem _objectives = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private RoleSystem _role = default!;
    [Dependency] private SharedJobSystem _job = default!;

    [SubscribeLocalEvent]
    private void OnGetProgress(Entity<CEObjectiveJobHeldByDepartmentConditionComponent> ent, ref CEGetObjectiveProgressEvent args)
    {
        if (!_proto.TryIndex(ent.Comp.Department, out var department))
            return;

        var progress = 0f;
        var query = EntityQueryEnumerator<CECharacterComponent, MindComponent>();
        while (query.MoveNext(out var uid, out var character, out var mind))
        {
            if (!_job.MindTryGetJobId(uid, out var job) ||
                job != ent.Comp.Job ||
                !_role.MindHasRole<CESecretRoleComponent>((uid, mind), out var roleEnt) ||
                roleEnt.Value.Comp2.Role is not { } role ||
                !department.Roles.Contains(role))
            {
                continue;
            }

            progress = MathF.Max(progress, _character.GetBodyState(character.Body) switch
            {
                CEBodyState.Alive => 1f,
                CEBodyState.Critical => 0.5f,
                _ => 0f,
            });
        }

        args.Progress = progress;
    }

    [SubscribeLocalEvent]
    private void OnRoleGranted(ref CESecretRoleGrantedEvent args)
    {
        RefreshAll();
    }

    // Covers losing a secret role, which raises no event of its own.
    [SubscribeLocalEvent]
    private void OnObjectivesChanged(ref CEObjectivesChangedEvent args)
    {
        RefreshAll();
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
        var query = EntityQueryEnumerator<CEObjectiveJobHeldByDepartmentConditionComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            _objectives.RefreshObjectiveProgress(uid);
        }
    }
}
