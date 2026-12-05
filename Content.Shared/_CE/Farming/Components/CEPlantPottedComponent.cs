using Robust.Shared.GameStates;

namespace Content.Shared._CE.Farming.Components;

/// <summary>
/// The plant grows inside a planter entity and asks it for resources. It dies once taken out.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class CEPlantPottedComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid Planter;
}
