using Content.Shared._CE.Character;
using Content.Shared.Mind;
using Content.Shared.Roles.Jobs;

namespace Content.Server._CE.Statistics.Collectors.RoundsFinishedAlive;

/// <summary>
/// Counts <see cref="CEStatistics.RoundsFinishedAlive"/> for characters whose body is still alive in the round at its end
/// and still has its player.
/// </summary>
public sealed partial class CERoundsFinishedAliveStatisticSystem : EntitySystem
{
    [Dependency] private CEStatisticSystem _statistic = default!;
    [Dependency] private CECharacterSystem _character = default!;
    [Dependency] private SharedJobSystem _job = default!;

    [SubscribeLocalEvent]
    private void OnCollect(CEStatisticsCollectEvent ev)
    {
        var query = EntityQueryEnumerator<CECharacterComponent, MindComponent>();
        while (query.MoveNext(out var mindId, out var character, out var mind))
        {
            // A character left by its player has none, so there is at most one per player.
            if (mind.UserId is not { } player ||
                _character.GetBodyState(character.Body) is not (CEBodyState.Alive or CEBodyState.Critical))
            {
                continue;
            }

            _statistic.AddStatistic(player, CEStatistics.RoundsFinishedAlive);

            if (!_job.MindTryGetJobId(mindId, out var jobId) || jobId is not { } job)
                continue;

            _statistic.AddStatistic(player, CEStatistics.RoundsFinishedAliveJob, job);

            _job.TryGetAllDepartments(job.Id, out var departments);
            foreach (var department in departments)
            {
                _statistic.AddStatistic(player, CEStatistics.RoundsFinishedAliveDepartment, department.ID);
            }
        }
    }
}
