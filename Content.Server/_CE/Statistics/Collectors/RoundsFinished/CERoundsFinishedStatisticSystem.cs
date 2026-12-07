using Content.Shared._CE.Character;
using Content.Shared.Roles.Jobs;
using Robust.Shared.Player;

namespace Content.Server._CE.Statistics.Collectors.RoundsFinished;

/// <summary>
/// Counts <see cref="CEStatistics.RoundsFinished"/> for every player connected at the round end who played
/// a lobby character in it, whatever happened to that character.
/// </summary>
public sealed partial class CERoundsFinishedStatisticSystem : EntitySystem
{
    [Dependency] private ISharedPlayerManager _player = default!;
    [Dependency] private CEStatisticSystem _statistic = default!;
    [Dependency] private CECharacterSystem _character = default!;
    [Dependency] private SharedJobSystem _job = default!;

    [SubscribeLocalEvent]
    private void OnCollect(CEStatisticsCollectEvent ev)
    {
        foreach (var session in _player.Sessions)
        {
            var player = session.UserId;
            if (!_character.TryGetCharacter(player, out var character))
                continue;

            _statistic.AddStatistic(player, CEStatistics.RoundsFinished);

            if (!_job.MindTryGetJobId(character.Value.Owner, out var jobId) || jobId is not { } job)
                continue;

            _statistic.AddStatistic(player, CEStatistics.RoundsFinishedJob, job);

            _job.TryGetAllDepartments(job.Id, out var departments);
            foreach (var department in departments)
            {
                _statistic.AddStatistic(player, CEStatistics.RoundsFinishedDepartment, department.ID);
            }
        }
    }
}
