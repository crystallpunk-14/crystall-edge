using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Server.GameTicking;
using Content.Shared._CE.Objectives.Components;
using Content.Shared._CE.RoundEnd;
using Content.Shared._CE.Roles;
using Content.Shared.GameTicking.Components;
using Content.Shared.Mind;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Roles;

public sealed partial class CESecretRoleSelectionSystem
{
    [Dependency] private CESecretRoleIconSystem _roleIcon = default!;

    /// <summary>
    /// Looks up a mind's current and original secret role, for the round-end player manifest (see
    /// <c>GameTicker.RoundFlow.cs</c>'s <c>ShowRoundEndScoreboard</c>). False if the mind never
    /// held a secret role.
    /// </summary>
    public bool TryGetSecretRoles(EntityUid mindId,
        [NotNullWhen(true)] out ProtoId<CESecretRolePrototype>? role,
        out ProtoId<CESecretRolePrototype>? originalRole)
    {
        role = null;
        originalRole = null;

        if (!_role.MindHasRole<CESecretRoleComponent>(mindId, out var roleEnt) ||
            roleEnt.Value.Comp2.Role is not { } roleId)
            return false;

        role = roleId;
        originalRole = roleEnt.Value.Comp2.OriginalRole;
        return true;
    }

    [SubscribeLocalEvent]
    private void OnRunLevelChanged(GameRunLevelChangedEvent args)
    {
        if (args.New == GameRunLevel.PostRound)
            _roleIcon.RevealAllRoleIcons();
    }

    /// <summary>
    /// Describes the factions of the round for the round end window: each faction's shared objectives
    /// and every member's faction and personal objectives.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnBuildRoundEndSummary(CEBuildRoundEndSummaryEvent args)
    {
        var rules = QueryAllRules();
        if (!rules.MoveNext(out _, out var component, out _))
            return;

        foreach (var (department, members) in GetActiveDepartments())
        {
            var departmentId = new ProtoId<CESecretDepartmentPrototype>(department.ID);
            var shared = new List<CERoundEndObjective>();

            if (component.DepartmentObjectiveHolders.TryGetValue(department.ID, out var holderUid))
            {
                foreach (var objective in _objectives.GetObjectives(holderUid))
                {
                    shared.Add(MakeRoundEndObjective(objective.AsNullable()));
                }
            }

            args.Factions.Add(new CERoundEndFaction(departmentId, shared.ToArray()));

            foreach (var (mindId, _, _, _) in members)
            {
                var personal = new List<CERoundEndObjective>();
                var owned = CompOrNull<CEObjectiveHolderComponent>(mindId)?.OwnedObjectives ?? [];

                foreach (var objectiveUid in owned)
                {
                    if (!TryComp<CEObjectiveComponent>(objectiveUid, out var objectiveComp))
                        continue;

                    personal.Add(MakeRoundEndObjective((objectiveUid, objectiveComp)));
                }

                args.SetPlayer(mindId, departmentId, personal.ToArray());
            }
        }
    }

    private CERoundEndObjective MakeRoundEndObjective(Entity<CEObjectiveComponent?> objective)
    {
        _objectives.RefreshObjectiveProgress(objective);

        return new CERoundEndObjective(
            Name(objective),
            _objectives.GetProgress(objective),
            _objectives.IsCompleted(objective));
    }

    /// <summary>
    /// Groups every mind that currently holds a secret role by its faction, ordered by
    /// <see cref="CESecretDepartmentPrototype.Weight"/> (highest first) - mirrors
    /// <c>ESSharedSecretIdentitySystem.GetOrderedOrganizations</c> upstream.
    /// </summary>
    private List<(CESecretDepartmentPrototype Department, List<(EntityUid MindId, MindComponent Mind, CESecretRolePrototype Role, ProtoId<CESecretRolePrototype>? OriginalRole)> Members)>
        GetActiveDepartments()
    {
        var grouped =
            new Dictionary<string, (CESecretDepartmentPrototype Department, List<(EntityUid, MindComponent, CESecretRolePrototype, ProtoId<CESecretRolePrototype>?)> Members)>();

        var query = EntityQueryEnumerator<MindComponent>();
        while (query.MoveNext(out var mindId, out var mindComp))
        {
            if (!_role.MindHasRole<CESecretRoleComponent>((mindId, mindComp), out var roleEnt))
                continue;

            if (roleEnt.Value.Comp2.Role is not { } roleId ||
                !_proto.TryIndex(roleId, out var role) ||
                !TryGetDepartment(roleId, out var department))
                continue;

            if (!grouped.TryGetValue(department.ID, out var entry))
            {
                entry = (department, new List<(EntityUid, MindComponent, CESecretRolePrototype, ProtoId<CESecretRolePrototype>?)>());
                grouped[department.ID] = entry;
            }

            entry.Members.Add((mindId, mindComp, role, roleEnt.Value.Comp2.OriginalRole));
        }

        return grouped.Values.OrderByDescending(entry => entry.Department.Weight).ThenBy(entry => entry.Department.ID).ToList();
    }
}
