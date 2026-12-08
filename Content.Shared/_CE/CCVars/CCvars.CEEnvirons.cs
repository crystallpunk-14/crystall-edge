using Robust.Shared.Configuration;

namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    /// <summary>
    /// Whether stations generate their environs on startup. Disabled in the development preset to speed up loading.
    /// </summary>
    public static readonly CVarDef<bool> CEEnvironsEnabled =
        CVarDef.Create("environs.enabled", true, CVar.SERVERONLY);

    /// <summary>
    /// Forces the seed of the next environs generation. 0 = random seed each round.
    /// The seed actually used is always written to the server log.
    /// </summary>
    public static readonly CVarDef<int> CEEnvironsSeed =
        CVarDef.Create("environs.seed", 0, CVar.SERVERONLY);
}
