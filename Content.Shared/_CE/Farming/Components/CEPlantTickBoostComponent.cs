namespace Content.Shared._CE.Farming.Components;

/// <summary>
/// The plant temporarily updates more often.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class CEPlantTickBoostComponent : Component
{
    [DataField]
    public float Multiplier = 1f;

    [DataField, AutoPausedField]
    public TimeSpan EndTime = TimeSpan.Zero;
}
