using Robust.Shared.Prototypes;

namespace Content.Shared._CE.MurkShield;

/// <summary>
/// Creates one murk shield per dawn: right at dawn if powered, otherwise as soon as power returns before sunset.
/// </summary>
[RegisterComponent]
public sealed partial class CEMurkShieldGeneratorComponent : Component
{
    [DataField]
    public EntProtoId Shield = "CEMurkShield";

    /// <summary>
    /// Set at dawn, cleared once this generator has created its shield for that day.
    /// </summary>
    [DataField]
    public bool ShieldPending;
}
