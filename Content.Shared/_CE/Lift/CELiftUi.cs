using Robust.Shared.Serialization;

namespace Content.Shared._CE.Lift;

/// <summary>
/// The floor menu of a lift platform, opened by its button.
/// </summary>
[Serializable, NetSerializable]
public enum CELiftPlatformUiKey : byte
{
    Key,
}

/// <summary>
/// The floors the platform can ride to (Z-level depths, lowest first), where it is and its lift device's level.
/// </summary>
[Serializable, NetSerializable]
public sealed class CELiftPlatformBuiState(List<int> stops, int level, int home) : BoundUserInterfaceState
{
    public readonly List<int> Stops = stops;
    public readonly int Level = level;
    public readonly int Home = home;
}

/// <summary>
/// Sends the platform to <see cref="Level"/> (a Z-level depth).
/// </summary>
[Serializable, NetSerializable]
public sealed class CELiftRideMessage(int level) : BoundUserInterfaceMessage
{
    public readonly int Level = level;
}
