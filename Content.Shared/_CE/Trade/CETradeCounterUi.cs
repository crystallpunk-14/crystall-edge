using Content.Shared._CE.Trade.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._CE.Trade;

[Serializable, NetSerializable]
public enum CETradeCounterUiKey : byte
{
    Key,
}

/// <summary>
/// One offer of the night's party.
/// </summary>
[DataDefinition, Serializable, NetSerializable]
public partial record struct CETradePartyEntry
{
    /// <summary>
    /// Deals left tonight, unlimited when null.
    /// </summary>
    [DataField]
    public int? Stock;

    /// <summary>
    /// Unrounded coins the player pays for one deal, see <see cref="CESharedTradeSystem.GetTotal"/>.
    /// </summary>
    [DataField]
    public double Pay;

    /// <summary>
    /// Unrounded coins the player receives for one deal.
    /// </summary>
    [DataField]
    public double Receive;
}

/// <summary>
/// The night's party. The state is cached on the counter and seen by everyone who opens it, so nothing in it
/// may depend on the player: a flash of another player's tabs would give their secret role away.
/// </summary>
[Serializable, NetSerializable]
public sealed class CETradeCounterState(Dictionary<ProtoId<CETradeOfferPrototype>, CETradePartyEntry> offers)
    : BoundUserInterfaceState
{
    public readonly Dictionary<ProtoId<CETradeOfferPrototype>, CETradePartyEntry> Offers = offers;
}

/// <summary>
/// Asks the server which lists the sender can use, answered with <see cref="CETradeListsMessage"/>.
/// </summary>
[Serializable, NetSerializable]
public sealed class CETradeListsRequestMessage : BoundUserInterfaceMessage;

/// <summary>
/// Lists available to the one player it is sent to, in tab order.
/// </summary>
[Serializable, NetSerializable]
public sealed class CETradeListsMessage(List<ProtoId<CETradeListPrototype>> lists) : BoundUserInterfaceMessage
{
    public readonly List<ProtoId<CETradeListPrototype>> Lists = lists;
}

[Serializable, NetSerializable]
public sealed class CETradeDealMessage(ProtoId<CETradeOfferPrototype> offer, int count) : BoundUserInterfaceMessage
{
    public readonly ProtoId<CETradeOfferPrototype> Offer = offer;
    public readonly int Count = count;
}
