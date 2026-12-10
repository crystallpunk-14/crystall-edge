namespace Content.Server._CE.Objectives.Components;

/// <summary>
/// Marks an objective whose progress is how many soul deals the holder has closed, out of
/// <see cref="Required"/> - which scales with the number of active players when the objective is created.
/// </summary>
[RegisterComponent]
public sealed partial class CEObjectiveSoulDealsConditionComponent : Component
{
    /// <summary>
    /// One more required deal per this many active players.
    /// </summary>
    [DataField]
    public int PlayersPerDeal = 8;

    [DataField]
    public int MinRequired = 2;

    [DataField]
    public int MaxRequired = 5;

    /// <summary>
    /// Title LocId, passed the "count" argument once <see cref="Required"/> is known.
    /// </summary>
    [DataField]
    public LocId? Title;

    [DataField]
    public int Required = 1;

    [DataField]
    public int Deals;
}
