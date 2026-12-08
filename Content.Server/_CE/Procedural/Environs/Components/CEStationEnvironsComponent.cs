using Robust.Shared.Prototypes;

namespace Content.Server._CE.Procedural.Environs.Components;

/// <summary>
/// Generates <see cref="Environs"/> around the station once its z-network is loaded, before players spawn.
/// </summary>
[RegisterComponent, Access(typeof(CEEnvironsSystem))]
public sealed partial class CEStationEnvironsComponent : Component
{
    [DataField(required: true)]
    public ProtoId<CEEnvironsMapPrototype> Environs;
}
