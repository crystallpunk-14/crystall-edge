using System.Numerics;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Trade.Components;

/// <summary>
/// Sells the items put into it at the prices set by whoever filled it, while its lock is closed.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(CESharedShowcaseSystem))]
public sealed partial class CEShowcaseComponent : Component
{
    /// <summary>
    /// Where the goods of each slot are shown, relative to the showcase.
    /// </summary>
    [DataField(required: true)]
    public List<Vector2> Slots = new();

    /// <summary>
    /// Price of each slot in copper coins, zero gives the item away.
    /// </summary>
    [DataField, AutoNetworkedField]
    public List<int> Prices = new();

    /// <summary>
    /// Earned and not yet withdrawn, in copper coins.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int Money;

    [DataField]
    public EntProtoId DisplayEntity = "CEShowcaseDisplay";

    [DataField]
    public SoundSpecifier TradeSound = new SoundPathSpecifier("/Audio/_CE/Effects/cash.ogg")
    {
        Params = AudioParams.Default.WithVariation(0.1f),
    };

    [DataField]
    public SoundSpecifier WithdrawSound = new SoundCollectionSpecifier("CECoins");
}
