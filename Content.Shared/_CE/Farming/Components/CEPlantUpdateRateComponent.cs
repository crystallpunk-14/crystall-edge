namespace Content.Shared._CE.Farming.Components;

/// <summary>
/// The plant updates more or less often than its <see cref="CEPlantComponent.UpdateFrequency"/> says.
/// </summary>
[RegisterComponent]
public sealed partial class CEPlantUpdateRateComponent : Component
{
    /// <summary>
    /// How many times more often the plant updates
    /// </summary>
    [DataField]
    public float Multiplier = 1f;
}
