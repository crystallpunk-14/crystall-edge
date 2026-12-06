using Content.Shared.EntityTable.EntitySelectors;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Loot;

/// <summary>
/// A category of loot. Receivers (<see cref="Components.CELootReceiverComponent"/>) declare how strongly they accept each group.
/// </summary>
[Prototype("lootGroup")]
public sealed partial class CELootGroupPrototype : IPrototype
{
    [ViewVariables]
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// Items that must appear somewhere in the city, each rolled once per round and placed on a receiver accepting this group.
    /// </summary>
    [DataField]
    public EntityTableSelector? Guaranteed;

    /// <summary>
    /// Random background loot of this group. Used to top receivers up to their fill amount.
    /// </summary>
    [DataField]
    public EntityTableSelector? Endless;
}
