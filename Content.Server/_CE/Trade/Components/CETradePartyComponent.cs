using Content.Shared._CE.Trade;
using Content.Shared._CE.Trade.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Trade.Components;

/// <summary>
/// The night's offers and what's left of them, shared by every counter of a station
/// (of a map when there is no station). Removed at dawn.
/// </summary>
[RegisterComponent]
public sealed partial class CETradePartyComponent : Component
{
    [DataField]
    public Dictionary<ProtoId<CETradeOfferPrototype>, CETradePartyEntry> Offers = new();
}
