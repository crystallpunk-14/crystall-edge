using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;

namespace Content.Shared._CE.StatusEffect.RemoveOnDamage;

/// <summary>
/// Status effect that ends when the owner takes damage that would interrupt a do-after.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CERemoveOnDamageStatusEffectComponent : Component
{
    /// <summary>
    /// The least damage taken at once that ends the effect.
    /// </summary>
    [DataField]
    public FixedPoint2 Threshold = 1;
}
