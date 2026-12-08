using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared._CE.PulseProjector;

[Serializable, NetSerializable]
public enum CEPulseProjectorUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum CEPulseStatus : byte
{
    Alive,
    Critical,
    Dead,
}

/// <summary>
/// One anonymous dot on the projector's map. Color and blinking are set only when they override the status look.
/// </summary>
[Serializable, NetSerializable]
public readonly record struct CEPulseBlip(
    NetCoordinates Coordinates,
    CEPulseStatus Status,
    Color? Color = null,
    bool? Blinks = null,
    float Scale = 1f);

[Serializable, NetSerializable]
public sealed class CEPulseProjectorBoundUserInterfaceState(List<CEPulseBlip> blips) : BoundUserInterfaceState
{
    public readonly List<CEPulseBlip> Blips = blips;
}

/// <summary>
/// True while anyone shown on the island is in critical condition or dead. Switches the projector's status layer.
/// </summary>
[Serializable, NetSerializable]
public enum CEPulseProjectorVisuals : byte
{
    Alert,
}
