using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Swimming;

/// <summary>
/// Added by the server to a mob while the water under it is deep enough to swim, removed once it gets out.
/// While present the mob is weightless, ignores z-gravity and moves slowly against the water's resistance.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, Access(typeof(CESharedSwimmingSystem))]
public sealed partial class CESwimmerComponent : Component
{
    /// <summary>
    /// Depth of the z-level the swimmer keeps itself on.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int TargetMapHeight;

    /// <summary>
    /// Maximum vertical speed (z-levels per second) used to reach the target height.
    /// </summary>
    [DataField]
    public float SwimSpeed = 0.6f;

    /// <summary>
    /// Top swimming speed as a fraction of the mob's walking (or sprinting) speed.
    /// </summary>
    [DataField]
    public float SpeedModifier = 0.35f;

    /// <summary>
    /// How fast the swimmer picks up speed.
    /// </summary>
    [DataField]
    public float Acceleration = 3f;

    /// <summary>
    /// Water resistance per second while a movement key is held: a mob jumping in at a run slows down quickly.
    /// </summary>
    [DataField]
    public float Friction = 3f;

    /// <summary>
    /// Water resistance per second with no movement input.
    /// Lower than <see cref="Friction"/>, so the swimmer glides a little.
    /// </summary>
    [DataField]
    public float FrictionNoInput = 1.5f;

    [DataField]
    public EntProtoId UpActionProto = "CEActionSwimUp";

    [DataField, AutoNetworkedField]
    public EntityUid? UpActionEntity;

    [DataField]
    public EntProtoId DownActionProto = "CEActionSwimDown";

    [DataField, AutoNetworkedField]
    public EntityUid? DownActionEntity;
}
