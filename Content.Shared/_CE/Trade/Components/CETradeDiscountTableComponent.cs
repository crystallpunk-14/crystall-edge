using Content.Shared._CE.Trade.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Trade.Components;

/// <summary>
/// Stocks the trade table with random purchases of <see cref="Lists"/> at a reduced price. Anyone can buy them,
/// they don't use up the city's stock, and every slot sells once per night.
/// </summary>
[RegisterComponent, Access(typeof(CESharedTradeSystem))]
public sealed partial class CETradeDiscountTableComponent : Component
{
    [DataField(required: true)]
    public List<ProtoId<CETradeListPrototype>> Lists = new();

    /// <summary>
    /// Fraction of the normal price the buyer pays.
    /// </summary>
    [DataField]
    public float PriceMultiplier = 0.25f;

    /// <summary>
    /// Slots already sold from tonight; cleared when the next night starts.
    /// </summary>
    [DataField]
    public HashSet<int> SoldSlots = new();
}
