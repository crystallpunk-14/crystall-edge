namespace Content.Server._CE.Objectives.Components;

/// <summary>
/// Marks a Lucson Sphere restoration objective, completed only when the Restoration Ritual succeeds.
/// See <see cref="Content.Server._CE.Objectives.Systems.CEObjectiveLucsonSphereRestoreConditionSystem"/>.
/// </summary>
[RegisterComponent]
public sealed partial class CEObjectiveLucsonSphereRestoreConditionComponent : Component
{
    /// <summary>
    /// Replaces the objective's description with <see cref="Description"/> and the round's prices.
    /// </summary>
    [DataField]
    public bool ListPrices = true;

    /// <summary>
    /// Opening line of the description, followed by one line per round price.
    /// </summary>
    [DataField]
    public LocId Description = "ce-objective-city-restore-desc";

    /// <summary>
    /// Shown instead of the price list until the round's prices are rolled.
    /// </summary>
    [DataField]
    public LocId UnknownPrices = "ce-objective-city-restore-desc-unknown";
}
