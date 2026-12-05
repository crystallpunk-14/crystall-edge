namespace Content.Shared._CE.Farming.Components;

/// <summary>
/// Layout of the plant's sprite, used to pick how it is fitted onto a wearer.
/// </summary>
[RegisterComponent]
public sealed partial class CEPlantHeadPatternComponent : Component
{
    [DataField(required: true)]
    public string Pattern = string.Empty;
}
