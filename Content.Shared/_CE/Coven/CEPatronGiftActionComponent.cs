using Content.Shared._CE.Skill.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Coven;

/// <summary>
/// An action that teaches its user one spell of their choice, once.
/// </summary>
[RegisterComponent]
public sealed partial class CEPatronGiftActionComponent : Component
{
    [DataField(required: true)]
    public List<ProtoId<CESkillPrototype>> Spells = new();

    /// <summary>
    /// The skill that gave this action, taken away once a spell is chosen.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<CESkillPrototype> Skill;
}
