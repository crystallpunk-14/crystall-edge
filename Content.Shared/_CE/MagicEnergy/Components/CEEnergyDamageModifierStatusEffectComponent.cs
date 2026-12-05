using Robust.Shared.GameStates;

namespace Content.Shared._CE.MagicEnergy.Components;

/// <summary>
/// Scales the harm from magic energy overcharge and deficit. Zero removes it completely, along with its effects.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CEEnergyDamageModifierStatusEffectComponent : Component
{
    [DataField]
    public float OverchargeMultiplier = 1f;

    [DataField]
    public float DeficitMultiplier = 1f;
}
