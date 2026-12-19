using Content.Shared.Administration;
using Content.Shared.CCVar.CVarAccess;
using Robust.Shared.Configuration;

namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    /// <summary>
    /// Whether the spawn director brings mobs around players outside the city.
    /// </summary>
    [CVarControl(AdminFlags.VarEdit)]
    public static readonly CVarDef<bool> CEMobSpawnEnabled =
        CVarDef.Create("ce.mob_spawn.enabled", true, CVar.SERVERONLY);

    /// <summary>
    /// The director stops buying while this many of its mobs are alive on the whole server.
    /// </summary>
    [CVarControl(AdminFlags.VarEdit)]
    public static readonly CVarDef<int> CEMobSpawnServerLimit =
        CVarDef.Create("ce.mob_spawn.server_limit", 80, CVar.SERVERONLY);
}
