namespace Content.Server._CE.MobSpawn;

/// <summary>
/// A mob brought by the spawn director or its command: counts toward the director's limits.
/// </summary>
[RegisterComponent]
public sealed partial class CESpawnedMobComponent : Component
{
    /// <summary>
    /// Last time a player was close enough to keep the mob around.
    /// </summary>
    [DataField]
    public TimeSpan LastPlayerNearby;
}

/// <summary>
/// The player's share of the spawn budget. Players close to each other pool their shares.
/// </summary>
[RegisterComponent]
public sealed partial class CEMobSpawnBudgetComponent : Component
{
    [DataField]
    public float Budget;
}
