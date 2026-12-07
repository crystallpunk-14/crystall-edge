using System.Numerics;
using Robust.Shared.GameStates;

namespace Content.Shared._CE.Trade.Components;

/// <summary>
/// Stands for an item of a locked showcase: looks and examines like it, and is clicked to buy it.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(raiseAfterAutoHandleState: true)]
[Access(typeof(CESharedShowcaseSystem))]
public sealed partial class CEShowcaseDisplayComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid? Item;

    [DataField, AutoNetworkedField]
    public int Slot;

    [DataField, AutoNetworkedField]
    public int Price;

    [DataField]
    public Vector2 Scale = new(0.85f, 0.85f);
}
