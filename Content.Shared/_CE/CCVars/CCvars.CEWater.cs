using Content.Shared.Administration;
using Content.Shared.CCVar.CVarAccess;
using Robust.Shared.Configuration;

namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    /// <summary>
    /// Whether simulated water flows. Off: water stays where it is.
    /// </summary>
    [CVarControl(AdminFlags.VarEdit)]
    public static readonly CVarDef<bool> CEWaterEnabled =
        CVarDef.Create("ce.water.enabled", true, CVar.SERVERONLY);

    /// <summary>
    /// Seconds between water simulation steps.
    /// </summary>
    [CVarControl(AdminFlags.VarEdit)]
    public static readonly CVarDef<float> CEWaterStepInterval =
        CVarDef.Create("ce.water.step_interval", 0.05f, CVar.SERVERONLY);

    /// <summary>
    /// Maximum milliseconds per server tick spent on water simulation. An unfinished step continues next tick.
    /// </summary>
    [CVarControl(AdminFlags.VarEdit)]
    public static readonly CVarDef<float> CEWaterMaxProcessTime =
        CVarDef.Create("ce.water.max_process_time", 2f, CVar.SERVERONLY);

    /// <summary>
    /// Seconds between sending changed water chunks to clients.
    /// </summary>
    [CVarControl(AdminFlags.VarEdit)]
    public static readonly CVarDef<float> CEWaterNetworkInterval =
        CVarDef.Create("ce.water.network_interval", 0.25f, CVar.SERVERONLY);
}
