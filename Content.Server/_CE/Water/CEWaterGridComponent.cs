using System.Numerics;
using Content.Shared._CE.Water;

namespace Content.Server._CE.Water;

/// <summary>
/// Simulated water on a grid (on CE z-levels the grid is the z-level map itself). Added automatically when water
/// first appears on the grid.
/// </summary>
[RegisterComponent, Access(typeof(CEWaterSystem))]
public sealed partial class CEWaterGridComponent : Component
{
    [DataField]
    public Dictionary<Vector2i, CEWaterMassChunk> Chunks = new();

    /// <summary>
    /// Endless water: these tiles always hold the given mass, giving as much water as flows away and swallowing
    /// any excess. An ocean or a lake fed by springs is painted with them.
    /// </summary>
    [DataField]
    public Dictionary<Vector2i, float> Sources = new();

    /// <summary>
    /// Source tiles that are a river: their water always flows with this current, in tiles per second.
    /// </summary>
    [DataField]
    public Dictionary<Vector2i, Vector2> Rivers = new();

    /// <summary>
    /// Currents of flowing water, in tiles per second, by tile. Not saved: they die away within seconds anyway.
    /// </summary>
    [ViewVariables]
    public Dictionary<Vector2i, Vector2> Currents = new();

    /// <summary>
    /// Water falling into a tile from the level above, in mass per second, by tile: the waterfalls. Not saved.
    /// </summary>
    [ViewVariables]
    public Dictionary<Vector2i, float> Falls = new();

    /// <summary>
    /// Tiles processed every simulation step. A tile falls asleep after a few steps without flow.
    /// </summary>
    [ViewVariables]
    public HashSet<Vector2i> Active = new();

    /// <summary>
    /// Steps each active tile has spent without flow.
    /// </summary>
    [ViewVariables]
    public Dictionary<Vector2i, byte> IdleSteps = new();

    /// <summary>
    /// Chunks whose visible depth changed since they were last sent to clients.
    /// </summary>
    [ViewVariables]
    public HashSet<Vector2i> DirtyChunks = new();

    /// <summary>
    /// Whether a wall or closed door keeps water out of a tile. Cleared when the tile or its airtightness changes.
    /// </summary>
    [ViewVariables]
    public Dictionary<Vector2i, bool> BlockedCache = new();
}

/// <summary>
/// Water mass of an 8x8 block of tiles. 1 fills a tile up to the full height of its z-level; tiles under pressure
/// hold slightly more.
/// </summary>
[DataDefinition]
public sealed partial class CEWaterMassChunk
{
    [DataField]
    public float[] Mass = new float[CEWaterChunk.Size * CEWaterChunk.Size];

    public bool IsEmpty()
    {
        foreach (var mass in Mass)
        {
            if (mass > 0)
                return false;
        }

        return true;
    }
}
