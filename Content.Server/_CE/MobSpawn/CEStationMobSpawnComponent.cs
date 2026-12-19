using Robust.Shared.Prototypes;

namespace Content.Server._CE.MobSpawn;

/// <summary>
/// Which mobs appear around players outside the city of this station.
/// </summary>
[RegisterComponent]
public sealed partial class CEStationMobSpawnComponent : Component
{
    [DataField(required: true)]
    public List<ProtoId<CEMobSpawnPrototype>> Spawns = new();
}
