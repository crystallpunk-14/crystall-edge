using Content.Shared.Maps;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Farming.Planter;

/// <summary>
/// The planter imitates a soil tile: only plants able to root in it can be planted, and they feed as if on that tile.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CEPlanterSoilComponent : Component
{
    [DataField(required: true)]
    public ProtoId<ContentTileDefinition> Tile;
}
