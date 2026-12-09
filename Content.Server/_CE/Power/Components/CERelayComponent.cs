namespace Content.Server._CE.Power.Components;

/// <summary>
/// Switch controlled by another network. The "coil" node only senses whether its network is powered,
/// and the contacts (the <see cref="Content.Server.Power.Nodes.CEConnectorCenterNode"/> of this entity) follow it.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class CERelayComponent : Component
{
    /// <summary>
    /// If true, the contacts are closed while the coil is NOT powered.
    /// </summary>
    [DataField]
    public bool NormallyClosed;

    /// <summary>
    /// How long the coil must hold its new state before the contacts follow.
    /// A change that reverts sooner is ignored.
    /// </summary>
    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(0.1f);

    /// <summary>
    /// Name of the node container node that senses the controlling network.
    /// </summary>
    [DataField]
    public string CoilNode = "coil";

    /// <summary>
    /// The coil state the contacts currently reflect.
    /// </summary>
    public bool Energized;

    /// <summary>
    /// When the contacts follow the coil. Null while the coil matches <see cref="Energized"/>.
    /// </summary>
    [AutoPausedField]
    public TimeSpan? SwitchTime;
}
