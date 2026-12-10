using Robust.Shared.GameStates;

namespace Content.Shared._CE.StatusEffect.RemoveOnMeleeSwing;

/// <summary>
/// Status effect that ends after the owner's next melee swing, hit or miss. The swing itself still
/// benefits from the effect.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CERemoveOnMeleeSwingStatusEffectComponent : Component;
