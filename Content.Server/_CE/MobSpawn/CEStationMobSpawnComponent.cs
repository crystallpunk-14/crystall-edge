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
    /// </summary>
    [DataField]
    public float MinDistance = 10f;

    /// <summary>
    /// How far from the player a pack may appear.
    /// </summary>
    [DataField]
    public float MaxDistance = 15f;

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

    [DataField]
    public TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    [DataField]
    public TimeSpan NextUpdate;

    /// <summary>
    /// Players this close on one level are one cluster.
    /// </summary>
    [DataField]
    public float ClusterRadius = 20f;

    /// <summary>
    /// Living mobs allowed around a lone player; also the most budget a cluster saves up.
    /// </summary>
    [DataField]
    public int ClusterLimit = 8;

    [DataField]
    public int LimitPerExtraPlayer = 3;

    /// <summary>
    /// Mobs within this distance of any cluster member count toward its limit.
    /// </summary>
    [DataField]
    public float CountRadius = 35f;

    /// <summary>
    /// Budget a lone player earns every second by day.
    /// </summary>
    [DataField]
    public float BudgetPerSecond = 0.1f;

    /// <summary>
    /// Part of that income every next member of a cluster adds; below 1 a group gets less than the sum of its members.
    /// </summary>
    [DataField]
    public float ExtraPlayerBudget = 0.5f;

    [DataField]
    public float NightMultiplier = 2f;

    /// <summary>
    /// Average time between purchases of a cluster; the moments themselves are random.
    /// </summary>
    [DataField]
    public TimeSpan SpendInterval = TimeSpan.FromSeconds(40);

    /// <summary>
    /// A purchase spends a random part of the saved budget, not less than this one.
    /// </summary>
    [DataField]
    public float MinSpendShare = 0.3f;

    /// <summary>
    /// How long a mob that appeared aware remembers where the players were.
    /// </summary>
    [DataField]
    public TimeSpan AwareMemory = TimeSpan.FromSeconds(30);

    /// <summary>
    /// A living spawned mob with no player within this distance for <see cref="DespawnDelay"/> is removed.
    /// </summary>
    [DataField]
    public float DespawnDistance = 35f;

    [DataField]
    public TimeSpan DespawnDelay = TimeSpan.FromSeconds(30);
}
