namespace Content.Server._CE.Procedural.Wildlands.Components;

/// <summary>
/// The river system the wildlands cut into this z-level (the one holding the water), shown by <c>cewildlands</c>.
/// </summary>
[RegisterComponent]
public sealed partial class CEWildlandsRiversComponent : Component
{
    /// <summary>
    /// Id of the <see cref="Effects.CERiverPreset"/> picked, or empty if there was no room for rivers.
    /// </summary>
    [DataField]
    public string Preset = string.Empty;

    /// <summary>
    /// Length of the main river, in course points (about a tile each).
    /// </summary>
    [DataField]
    public int MainLength;

    /// <summary>
    /// Tributaries the preset rolled, and how many of them found their way into the main river.
    /// </summary>
    [DataField]
    public int PlannedTributaries;

    [DataField]
    public int Tributaries;

    [DataField]
    public int WaterTiles;

    /// <summary>
    /// Small tributaries rising as brooks on the hills, each falling from a cliff into the head of its river.
    /// </summary>
    [DataField]
    public int Waterfalls;
}
