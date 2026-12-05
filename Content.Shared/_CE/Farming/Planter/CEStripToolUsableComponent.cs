using Robust.Shared.GameStates;

namespace Content.Shared._CE.Farming.Planter;

/// <summary>
/// Clicking this worn entity in the strip menu with an item in hand uses the item on it.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CEStripToolUsableComponent : Component;
