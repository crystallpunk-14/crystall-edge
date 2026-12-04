using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Lift;

/// <summary>
/// The lift: a device at the edge of a hole in the floor. When it appears it hangs a platform
/// (<see cref="CELiftPlatformComponent"/>) in the hole it faces. Taking it apart takes the platform away with it.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, Access(typeof(CELiftSystem))]
public sealed partial class CELiftDeviceComponent : Component
{
    [DataField]
    public EntProtoId PlatformPrototype = "CELiftPlatform";

    [DataField, AutoNetworkedField]
    public EntityUid? Platform;
}
