using Robust.Shared.Serialization;

namespace Content.Shared._CE.Power;

[Serializable, NetSerializable]
public enum CEPowerConsumerVisuals : byte
{
    Active,
}

[Serializable, NetSerializable]
public enum CERelayVisuals : byte
{
    /// <summary>
    /// Bool: the relay coil is powered.
    /// </summary>
    Energized,
}
