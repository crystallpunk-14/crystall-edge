using Content.Server._CE.Objectives.Components;
using Content.Server._CE.Roles;
using Content.Shared._CE.Character;
using Content.Shared._CE.Objectives.Components;
using Content.Shared.Mobs;

namespace Content.Server._CE.Objectives.Systems;

/// <summary>
/// Handles progress for <see cref="CEObjectiveRoleSurviveConditionComponent"/> - the average
/// survival of every body that held one of the listed roles - see <see cref="CEObjectiveDepartmentSurviveConditionSystem.GetProgress"/>.
/// </summary>
public sealed partial class CEObjectiveRoleSurviveConditionSystem : EntitySystem
{
    [Dependency] private CEObjectiveSystem _objectives = default!;
    [Dependency] private CEObjectiveDepartmentSurviveConditionSystem _departmentSurvive = default!;

    [SubscribeLocalEvent]
    private void OnInitialize(Entity<CEObjectiveRoleSurviveConditionComponent> ent, ref CEInitializeObjectiveEvent args)
    {
        _departmentSurvive.CollectBodies(ent.Comp.Bodies, ent.Comp.Roles);
    }

    [SubscribeLocalEvent]
    private void OnRoleGranted(ref CESecretRoleGrantedEvent args)
    {
        var query = EntityQueryEnumerator<CEObjectiveRoleSurviveConditionComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!_departmentSurvive.IsHolder(comp.Roles, args.Role, args.Original) || !comp.Bodies.Add(args.Body))
                continue;

            _objectives.RefreshObjectiveProgress(uid);
        }
    }

    // Only the body the character is in now counts, not the shell it has left behind.
    [SubscribeLocalEvent]
    private void OnRoleBodyChanged(ref CESecretRoleBodyChangedEvent args)
    {
        var query = EntityQueryEnumerator<CEObjectiveRoleSurviveConditionComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!comp.Bodies.Remove(args.OldBody))
                continue;

            comp.Bodies.Add(args.NewBody);
            _objectives.RefreshObjectiveProgress(uid);
        }
    }

    [SubscribeLocalEvent]
    private void OnGetProgress(Entity<CEObjectiveRoleSurviveConditionComponent> ent, ref CEGetObjectiveProgressEvent args)
    {
        args.Progress = _departmentSurvive.GetProgress(ent.Comp.Bodies, ent.Comp.Invert);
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
        var query = EntityQueryEnumerator<CEObjectiveRoleSurviveConditionComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            _objectives.RefreshObjectiveProgress(uid);
        }
    }
}
