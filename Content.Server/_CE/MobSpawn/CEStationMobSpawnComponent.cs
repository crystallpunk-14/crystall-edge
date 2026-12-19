using Robust.Shared.Prototypes;

namespace Content.Server._CE.MobSpawn;

/// <summary>
/// Which mobs appear around players outside the city of this station, and how far from them.
/// </summary>
[RegisterComponent]
public sealed partial class CEStationMobSpawnComponent : Component
{
    [DataField(required: true)]
    public List<ProtoId<CEMobSpawnPrototype>> Spawns = new();

    /// <summary>
    /// No mob appears closer than this to any living player, measured in plane across all z-levels.
    /// Must stay beyond the corner of the screen.
    /// </summary>
    [DataField]
    public float MinDistance = 14f;

    /// <summary>
    /// How far from the player a pack may appear.
    /// </summary>
    [DataField]
    public float MaxDistance = 22f;

    /// <summary>
    /// How far from the first mob of a pack the others may appear.
    /// </summary>
    [DataField]
    public float PackSpread = 2f;

    /// <summary>
    /// Random tiles tried per mob before it is skipped.
    /// </summary>
    [DataField]
    public int Attempts = 30;
}
