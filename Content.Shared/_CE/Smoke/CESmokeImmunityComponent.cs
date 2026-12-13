using Robust.Shared.GameStates;

namespace Content.Shared._CE.Smoke;

/// <summary>
/// Clothing with this component keeps its wearer from being affected by reagent clouds.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CESmokeImmunityComponent : Component;
