using Robust.Shared.Configuration;

namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    /// <summary>
    /// Seconds a soul has to spend in limbo before the portal to the lobby lets it through.
    /// </summary>
    public static readonly CVarDef<float>
        CELimboLobbyDelay = CVarDef.Create("ce.limbo.lobby_delay", 300f, CVar.SERVERONLY);
}
