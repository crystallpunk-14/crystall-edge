using Content.Shared._CE.EntityEffect;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._CE.Trade.Prototypes;

/// <summary>
/// A set of trade offers with shared access conditions; every list available to a player is a tab of the shop window.
/// </summary>
[Prototype("tradeList")]
public sealed partial class CETradeListPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    /// <summary>
    /// Small icon next to the name in the shop window's side menu.
    /// </summary>
    [DataField(required: true)]
    public SpriteSpecifier Icon = default!;

    /// <summary>
    /// Position of the list's tab, ascending.
    /// </summary>
    [DataField]
    public int Order;

    /// <summary>
    /// All of these must pass for a player to use the list. Without conditions everyone can.
    /// </summary>
    [DataField]
    public List<CEEntityCondition> Conditions = new();
}
