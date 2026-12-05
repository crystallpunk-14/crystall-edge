using Content.Shared._CE.Weather;
using Content.Shared.Weather;

namespace Content.Server._CE.ZLevels.Weather;

public sealed partial class CEPermanentWeatherSystem : EntitySystem
{
    [Dependency] private SharedWeatherSystem _weather = default!;

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<CEPermanentWeatherComponent> ent, ref MapInitEvent args)
    {
        _weather.TryAddWeather(ent.Owner, ent.Comp.Weather, out _);
    }
}
