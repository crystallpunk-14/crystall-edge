using Robust.Shared.Audio;

namespace Content.Shared._CE.Farming.Components;

/// <summary>
/// The plant can be pulled out by hand: everything grown is harvested and the plant is destroyed.
/// </summary>
[RegisterComponent]
public sealed partial class CEPlantUprootComponent : Component
{
    [DataField]
    public bool Enabled = true;

    /// <summary>
    /// Longer than cutting with a tool
    /// </summary>
    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(4);

    [DataField]
    public SoundSpecifier Sound = new SoundCollectionSpecifier("CEGrassGathering");
}
