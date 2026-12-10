using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Trade.Components;

/// <summary>
/// A shop counter: opens the trade window over the night's party. Exists only until dawn.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CETradeCounterComponent : Component
{
    [DataField]
    public SoundSpecifier TradeSound = new SoundPathSpecifier("/Audio/_CE/Effects/cash.ogg")
    {
        Params = AudioParams.Default.WithVariation(0.1f),
    };

    /// <summary>
    /// Left in place of the counter when it dissolves at dawn.
    /// </summary>
    [DataField]
    public EntProtoId DissolveEffect = "CEWerewolfShadowStepEffect";

    /// <summary>
    /// How long the counter still counts as busy after a trade window is closed.
    /// </summary>
    [DataField]
    public TimeSpan Linger = TimeSpan.FromSeconds(2);

    /// <summary>
    /// End of the <see cref="Linger"/> after the last closed window. Server only.
    /// </summary>
    [DataField]
    public TimeSpan ServedUntil;

    /// <summary>
    /// The shadow that took this counter. Server only.
    /// </summary>
    [DataField]
    public EntityUid? Attendant;
}
