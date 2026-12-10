using Robust.Shared.GameStates;

namespace Content.Shared._CE.StatusEffect.RemoveOnMobStateChange;

/// <summary>
/// Status effect that ends when the owner's mob state changes, e.g. on falling into critical or dying.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CERemoveOnMobStateChangeStatusEffectComponent : Component;
