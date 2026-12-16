using Robust.Shared.Utility;

namespace Content.Shared._CE.Farming.Components;

/// <summary>
/// Layout of the plant's sprite, used to pick how it is fitted onto a wearer.
/// </summary>
[RegisterComponent]
public sealed partial class CEPlantHeadPatternComponent : Component
{
    [DataField(required: true)]
    public string Pattern = string.Empty;

    /// <summary>
    /// RSI drawn on a wearer instead of the plant's own one, with the same state names.
    /// </summary>
    [DataField]
    public ResPath? Sprite;
}
