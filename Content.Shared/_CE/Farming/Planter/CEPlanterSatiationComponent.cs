using Robust.Shared.GameStates;

namespace Content.Shared._CE.Farming.Planter;

/// <summary>
/// The plant feeds on the planter's hunger and thirst, but keeps growing when they run out.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CEPlanterSatiationComponent : Component
{
    /// <summary>
    /// Maximum resource given to the plant per plant update
    /// </summary>
    [DataField]
    public float ResourcePerUpdate = 1f;

    [DataField]
    public float HungerPerResource = 3f;

    [DataField]
    public float ThirstPerResource = 12f;
}
