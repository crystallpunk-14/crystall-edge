using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Farming.Planter;

/// <summary>
/// An entity that holds a growing plant in one of its containers. Where the plant gets its resource from
/// is decided by other components of the planter, see <see cref="CEPlanterResourceEvent"/>.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CEPlanterComponent : Component
{
    /// <summary>
    /// Container holding the plant. May be an inventory slot.
    /// </summary>
    [DataField(required: true), AutoNetworkedField]
    public string Slot = string.Empty;

    /// <summary>
    /// Checked against the components and tags of the plant prototype.
    /// </summary>
    [DataField]
    public EntityWhitelist? Whitelist;

    /// <inheritdoc cref="Whitelist"/>
    [DataField]
    public EntityWhitelist? Blacklist;

    /// <summary>
    /// Components the plant receives while growing in this planter.
    /// </summary>
    [DataField]
    public ComponentRegistry PlantComponents = new();

    /// <summary>
    /// Planting DoAfter when the planter is the one planting
    /// </summary>
    [DataField]
    public TimeSpan PlantSelfDelay = TimeSpan.FromSeconds(1.5);

    /// <summary>
    /// Planting DoAfter for everyone else
    /// </summary>
    [DataField]
    public TimeSpan PlantDelay = TimeSpan.FromSeconds(1.5);

    [DataField]
    public SoundSpecifier PlantSound = new SoundCollectionSpecifier("CEDigging");
}
