using Robust.Shared.Prototypes;

namespace Content.Shared._CE.MurkShield;

/// <summary>
/// Creates a murk shield at the moment of dawn, if powered. Every powered generator creates its own.
/// </summary>
[RegisterComponent]
public sealed partial class CEMurkShieldGeneratorComponent : Component
{
    [DataField]
    public EntProtoId Shield = "CEMurkShield";
}
