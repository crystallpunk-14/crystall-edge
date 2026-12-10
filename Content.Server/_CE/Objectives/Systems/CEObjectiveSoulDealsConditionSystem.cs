using Content.Server._CE.Objectives.Components;
using Content.Shared._CE.Objectives;
using Content.Shared._CE.Objectives.Components;
using Content.Shared.Mind;

namespace Content.Server._CE.Objectives.Systems;

/// <summary>
/// Handles progress for <see cref="CEObjectiveSoulDealsConditionComponent"/>.
/// </summary>
public sealed partial class CEObjectiveSoulDealsConditionSystem : EntitySystem
{
    [Dependency] private CEObjectiveRoleCountConditionSystem _roleCount = default!;
    [Dependency] private CEObjectiveSystem _objectives = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private SharedMindSystem _mind = default!;

    [SubscribeLocalEvent]
    private void OnInitialize(Entity<CEObjectiveSoulDealsConditionComponent> ent, ref CEInitializeObjectiveEvent args)
    {
        var playersPerDeal = Math.Max(1, ent.Comp.PlayersPerDeal);
        ent.Comp.Required = Math.Clamp(_roleCount.GetActivePlayerCount() / playersPerDeal,
            ent.Comp.MinRequired,
            ent.Comp.MaxRequired);

        if (ent.Comp.Title is { } title)
            _metaData.SetEntityName(ent, Loc.GetString(title, ("count", ent.Comp.Required)));
    }

    [SubscribeLocalEvent]
    private void OnGetProgress(Entity<CEObjectiveSoulDealsConditionComponent> ent, ref CEGetObjectiveProgressEvent args)
    {
        args.Progress = ent.Comp.Required <= 0
            ? 1f
            : Math.Min(1f, (float) ent.Comp.Deals / ent.Comp.Required);
    }

    /// <summary>
    /// Counts a closed deal towards the objectives of whoever controls <paramref name="trader"/>.
    /// </summary>
    public void AddDeal(EntityUid trader)
    {
        if (!_mind.TryGetMind(trader, out var mindId, out _))
            return;

        foreach (var objective in _objectives.GetObjectives(mindId))
        {
            if (!TryComp<CEObjectiveSoulDealsConditionComponent>(objective.Owner, out var deals))
                continue;

            deals.Deals++;
            _objectives.RefreshObjectiveProgress(objective.Owner);
        }
    }
}
