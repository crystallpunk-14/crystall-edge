using Content.Shared.Administration;
using Content.Shared.CCVar.CVarAccess;
using Robust.Shared.Configuration;

namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    /// <summary>
    /// Closed beta test launch schedule: rounds can only start inside of the scheduled windows. Disable for manual open launches. Temporary.
    /// </summary>
    [CVarControl(AdminFlags.Admin)]
    public static readonly CVarDef<bool> CEClosedBetaTest =
        CVarDef.Create("game.closed_beta_test", false, CVar.SERVERONLY);

    /// <summary>
    /// How many seconds the main character may stay alive and SSD before its player stops earning achievements and statistics.
    /// </summary>
    [CVarControl(AdminFlags.Admin)]
    public static readonly CVarDef<float> CEAchievementsSSDThreshold =
        CVarDef.Create("achievements.ssd_threshold", 600f, CVar.SERVERONLY);
}
