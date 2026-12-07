using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Statistics;

/// <summary>
/// All player statistics. Keys are stored in the database: renaming one drops collected data.
/// </summary>
public static class CEStatistics
{
    /// <summary>
    /// Rounds the player played a lobby character in and was still connected at the end of, dead or alive.
    /// The keys say "alive" because only survived rounds were counted before.
    /// </summary>
    public static readonly CEStatisticDef RoundsFinished = new("rounds_finished_alive", countsAfterLeaving: true);

    /// <summary>
    /// <see cref="RoundsFinished"/> split by the job of the player's last character.
    /// </summary>
    public static readonly CEStatisticDef<ProtoId<JobPrototype>> RoundsFinishedJob =
        new("rounds_finished_alive.job", countsAfterLeaving: true);

    /// <summary>
    /// <see cref="RoundsFinished"/> split by every department of the job of the player's last character.
    /// </summary>
    public static readonly CEStatisticDef<ProtoId<DepartmentPrototype>> RoundsFinishedDepartment =
        new("rounds_finished_alive.department", countsAfterLeaving: true);

    private static readonly Dictionary<string, CEStatisticDef> ByName = typeof(CEStatistics)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(f => f.FieldType == typeof(CEStatisticDef))
        .ToDictionary(f => f.Name, f => (CEStatisticDef) f.GetValue(null)!);

    /// <summary>
    /// Finds a plain statistic by its field name, for referencing statistics from YAML.
    /// </summary>
    public static bool TryGetByName(string name, [NotNullWhen(true)] out CEStatisticDef? stat)
    {
        return ByName.TryGetValue(name, out stat);
    }
}
