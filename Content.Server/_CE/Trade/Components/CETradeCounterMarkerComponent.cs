using Robust.Shared.Prototypes;

namespace Content.Server._CE.Trade.Components;

/// <summary>
/// Place where a shop counter appears for the night, turned the same way as the marker.
/// </summary>
[RegisterComponent]
public sealed partial class CETradeCounterMarkerComponent : Component
{
    [DataField]
    public EntProtoId Counter = "CETradeCounter";

    [DataField]
    public EntityUid? Spawned;
}
