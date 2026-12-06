using System.Numerics;
using Content.Shared.EntityTable.ValueSelector;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Loot.Components;

/// <summary>
/// A place where distributed loot ends up: spawned on the floor for markers, inserted into storage for containers.
/// </summary>
[RegisterComponent]
public sealed partial class CELootReceiverComponent : Component
{
    /// <summary>
    /// How strongly this receiver accepts each loot group.
    /// Used both to pick a receiver for guaranteed items and to pick the group of random fill items.
    /// </summary>
    [DataField(required: true)]
    public Dictionary<ProtoId<CELootGroupPrototype>, float> Weights = new();

    /// <summary>
    /// Minimum number of items this receiver should end up with. Guaranteed items count towards it, the rest is topped up from group Endless tables.
    /// </summary>
    [DataField]
    public NumberSelector Fill = new ConstantNumberSelector(1);

    /// <summary>
    /// Hard limit of items this receiver can be given. Unlimited if null.
    /// </summary>
    [DataField]
    public int? Capacity;

    /// <summary>
    /// Random scatter radius per axis for items spawned on the floor. Not used for containers.
    /// </summary>
    [DataField]
    public Vector2 Scatter = new(0.4f, 0.2f);

    /// <summary>
    /// Constant offset for items spawned on the floor. Markers usually sit on tables, whose sprites are shifted up by perspective.
    /// </summary>
    [DataField]
    public Vector2 Offset = new(0f, 0.25f);

    /// <summary>
    /// How many items were already given to this receiver.
    /// </summary>
    [DataField]
    public int Count;
}
