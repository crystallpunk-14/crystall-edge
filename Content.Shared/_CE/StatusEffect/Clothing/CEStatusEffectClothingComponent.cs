using Robust.Shared.Prototypes;

namespace Content.Shared._CE.StatusEffect.Clothing;

/// <summary>
/// Clothing that keeps a status effect on its wearer for as long as it is worn.
/// </summary>
[RegisterComponent]
public sealed partial class CEStatusEffectClothingComponent : Component
{
    [DataField(required: true)]
    public EntProtoId StatusEffect;
}
