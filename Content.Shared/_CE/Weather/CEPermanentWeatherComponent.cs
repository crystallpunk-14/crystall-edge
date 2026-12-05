using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Weather;

/// <summary>
/// Adds an endless weather to the map on map init.
/// </summary>
[RegisterComponent]
public sealed partial class CEPermanentWeatherComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Weather;
}
