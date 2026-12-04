using Content.Shared._CE.ZLevels.Mapping.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Limbo;

/// <summary>
/// Loads the limbo maps together with the station and describes how souls are made.
/// </summary>
[RegisterComponent, Access(typeof(CELimboSystem))]
public sealed partial class CEStationLimboComponent : Component
{
    [DataField]
    public ProtoId<CEZLevelMapPrototype> Map = "Limbo";

    /// <summary>
    /// Names of the components taken away from a species mob to make a soul of it.
    /// </summary>
    [DataField]
    public List<string> SoulRemoveComponents = new();

    /// <summary>
    /// Components given to a soul after the removal.
    /// </summary>
    [DataField]
    public ComponentRegistry SoulAddComponents = new();
}
