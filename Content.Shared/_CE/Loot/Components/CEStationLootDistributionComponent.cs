using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Loot.Components;

/// <summary>
/// On a station: distributes loot groups across its <see cref="CELootReceiverComponent"/>s when the station is initialized.
/// </summary>
[RegisterComponent]
public sealed partial class CEStationLootDistributionComponent : Component
{
    /// <summary>
    /// Set after the distribution ran, so it never runs twice.
    /// </summary>
    [DataField]
    public bool Distributed;

    /// <summary>
    /// Items placed per group during the last distribution. Used by the summary command.
    /// </summary>
    [DataField]
    public Dictionary<ProtoId<CELootGroupPrototype>, int> Placed = new();

    /// <summary>
    /// Guaranteed items that found no receiver, per group.
    /// </summary>
    [DataField]
    public Dictionary<ProtoId<CELootGroupPrototype>, int> Lost = new();
}
