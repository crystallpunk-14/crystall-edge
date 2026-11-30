namespace Content.Shared._CE.Water;

/// <summary>
/// A brush for the spawn menu: once placed, turns its tile into an endless water source holding the given depth
/// and deletes itself. The water lives in the grid's water data, so a whole ocean doesn't cost an entity per tile.
/// </summary>
[RegisterComponent]
public sealed partial class CEWaterSourcePlacerComponent : Component
{
    /// <summary>
    /// Depth (1..7) the source keeps; 7 fills the tile up to the full height of its z-level.
    /// </summary>
    [DataField]
    public byte Depth = CEWaterChunk.MaxDepth;

    /// <summary>
    /// If above zero, the source is a river flowing the way the brush faces at this speed, in tiles per second.
    /// </summary>
    [DataField]
    public float RiverSpeed;
}
