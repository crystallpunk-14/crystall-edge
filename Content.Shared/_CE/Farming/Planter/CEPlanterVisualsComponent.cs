using System.Numerics;

namespace Content.Shared._CE.Farming.Planter;

/// <summary>
/// Draws the plant inside the planter on top of the planter's sprite.
/// </summary>
[RegisterComponent]
public sealed partial class CEPlanterVisualsComponent : Component
{
    /// <summary>
    /// Shift of the plant relative to where it stands on the ground
    /// </summary>
    [DataField]
    public Vector2 Offset;

    /// <summary>
    /// Client only: sprite layers added for the current plant
    /// </summary>
    public HashSet<string> Layers = new();
}
