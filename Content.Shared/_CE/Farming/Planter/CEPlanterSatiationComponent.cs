using Content.Shared.Nutrition.Prototypes;
using Robust.Shared.GameStates;

namespace Content.Shared._CE.Farming.Planter;

/// <summary>
/// The plant feeds on the planter's hunger and thirst, never taking them below the thresholds.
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

    [DataField]
    public SatiationValue HungerThreshold = "Peckish";

    [DataField]
    public SatiationValue ThirstThreshold = "Thirsty";

    /// <summary>
    /// Hunger spent by the growth boost action
    /// </summary>
    [DataField]
    public float BoostHunger = 20f;

    /// <summary>
    /// Thirst spent by the growth boost action
    /// </summary>
    [DataField]
    public float BoostThirst = 60f;

    /// <summary>
    /// Resource the boost gives to the plant right away
    /// </summary>
    [DataField]
    public float BoostResource = 3f;

    /// <summary>
    /// How many times more often the plant updates while boosted
    /// </summary>
    [DataField]
    public float BoostMultiplier = 4f;

    [DataField]
    public TimeSpan BoostDuration = TimeSpan.FromSeconds(60);
}
