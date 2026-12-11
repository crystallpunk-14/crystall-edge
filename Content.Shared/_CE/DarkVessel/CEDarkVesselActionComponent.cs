using Content.Shared._CE.Skill.Prototypes;
using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._CE.DarkVessel;

/// <summary>
/// An action that moves the performer's mind into a dead creature: the body is fully healed and taken
/// over, while the old one drops dead. The performer stays who they were - secret role and objectives
/// included. Handled entirely on the server by <c>CEDarkVesselSystem</c>.
/// </summary>
[RegisterComponent]
public sealed partial class CEDarkVesselActionComponent : Component
{
    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Skills that move along with the mind, off the old body and onto the new one. Everything else
    /// stays with the body it was learned by.
    /// </summary>
    [DataField]
    public List<ProtoId<CESkillPrototype>> TransferredSkills = new();
}

/// <summary>
/// Raised by an action with <see cref="CEDarkVesselActionComponent"/>.
/// </summary>
public sealed partial class CEDarkVesselActionEvent : EntityTargetActionEvent;

[Serializable, NetSerializable]
public sealed partial class CEDarkVesselDoAfterEvent : SimpleDoAfterEvent
{
    /// <summary>
    /// The action that started the do-after - not passed as the do-after's "used" entity, since that
    /// one has to stay within reach of the user and the action never is.
    /// </summary>
    [NonSerialized]
    public EntityUid Action;
}

/// <summary>
/// Raised on the old body just before the mind leaves it for a new vessel, while it is still alive and dressed.
/// </summary>
[ByRefEvent]
public readonly record struct CEDarkVesselLeftBodyEvent(EntityUid NewBody);
