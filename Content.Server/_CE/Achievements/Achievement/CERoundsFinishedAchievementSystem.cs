using Content.Server._CE.Statistics;
using Content.Shared._CE.Achievements.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Achievements.Achievement;

/// <summary>
/// Grants achievements once the player has finished enough rounds. The achievement IDs say "alive" for the same reason as
/// the key of <see cref="CEStatistics.RoundsFinished"/>.
/// </summary>
public sealed partial class CERoundsFinishedAchievementSystem : EntitySystem
{
    [Dependency] private CEAchievementsSystem _achievement = default!;

    private static readonly (long Rounds, ProtoId<CEAchievementPrototype> Achievement)[] OverallThresholds =
    [
        (1, "RoundsFinishedAlive1"),
        (2, "RoundsFinishedAlive2"),
        (3, "RoundsFinishedAlive3"),
        (4, "RoundsFinishedAlive4"),
        (5, "RoundsFinishedAlive5"),
    ];

    [SubscribeLocalEvent]
    private void OnStatisticUpdated(CEStatisticUpdatedEvent ev)
    {
        var rounds = ev.GetTotalValue(CEStatistics.RoundsFinished);
        foreach (var (required, achievement) in OverallThresholds)
        {
            if (rounds >= required)
                TryGrant(ev, achievement);
        }
    }

    private void TryGrant(CEStatisticUpdatedEvent ev, ProtoId<CEAchievementPrototype> achievement)
    {
        if (_achievement.HasCachedAchievement(ev.UserId, achievement))
            return;

        // Forced: the round counts even for those who left their character.
        _ = _achievement.AddPlayerAchievementAsync(ev.UserId, achievement, force: true);
    }
}
