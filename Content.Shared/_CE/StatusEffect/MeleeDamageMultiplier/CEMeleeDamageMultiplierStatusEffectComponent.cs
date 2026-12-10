using Content.Shared.Whitelist;
using Robust.Shared.GameStates;

namespace Content.Shared._CE.StatusEffect.MeleeDamageMultiplier;

/// <summary>
/// Status effect that multiplies the damage of the owner's melee swings.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CEMeleeDamageMultiplierStatusEffectComponent : Component
{
    [DataField(required: true)]
    public float Multiplier = 1f;

    /// <summary>
    /// Only targets passing the whitelist take the multiplied damage. Null means everything.
    /// </summary>
    [DataField]
    public EntityWhitelist? Whitelist;
}
