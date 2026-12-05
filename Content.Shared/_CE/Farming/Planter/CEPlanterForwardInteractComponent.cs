using Robust.Shared.GameStates;

namespace Content.Shared._CE.Farming.Planter;

/// <summary>
/// Examining the planter or using an item on it affects the plant inside.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CEPlanterForwardInteractComponent : Component;
