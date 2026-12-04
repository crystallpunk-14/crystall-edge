using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared._CE.Lift;

/// <summary>
/// A lift platform hanging in a hole in the floor. It flies between Z-levels as a rigid
/// <see cref="Content.Shared._CE.ZLevels.Flight.Components.CEZFlyerComponent"/> and is moving ground for whatever
/// stands on it. See <see cref="CELiftSystem"/>.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, Access(typeof(CELiftSystem))]
public sealed partial class CELiftPlatformComponent : Component
{
    /// <summary>
    /// The lift device the platform hangs from (<see cref="CELiftDeviceComponent"/>).
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? Device;

    /// <summary>
    /// The level (Z-level depth) the platform belongs to; it rides at most <see cref="MaxLevels"/> away from it.
    /// Set from where the platform appears.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int Home;

    [DataField]
    public int MaxLevels = 3;

    /// <summary>
    /// Plays on a loop while the platform rides.
    /// </summary>
    [DataField]
    public SoundSpecifier? RideSound;

    /// <summary>
    /// Plays when the platform gets to its level.
    /// </summary>
    [DataField]
    public SoundSpecifier? StopSound;

    /// <summary>
    /// The playing <see cref="RideSound"/>. Kept by the server.
    /// </summary>
    [DataField]
    public EntityUid? RideSoundStream;
}
