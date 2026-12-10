using Content.Shared._CE.Skill.Prototypes;
using Content.Shared.Actions;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._CE.Coven;

public sealed partial class CEPatronGiftActionEvent : InstantActionEvent;

public sealed partial class CESoulContractActionEvent : InstantActionEvent;

[Serializable, NetSerializable]
public enum CESpellChoiceUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class CESpellChoiceState(List<ProtoId<CESkillPrototype>> spells) : BoundUserInterfaceState
{
    public readonly List<ProtoId<CESkillPrototype>> Spells = spells;
}

[Serializable, NetSerializable]
public sealed class CESpellChoiceMessage(ProtoId<CESkillPrototype> spell) : BoundUserInterfaceMessage
{
    public readonly ProtoId<CESkillPrototype> Spell = spell;
}

/// <summary>
/// Raised on the action that opened the spell choice menu, once its user picked a spell.
/// </summary>
[ByRefEvent]
public record struct CESpellChosenEvent(EntityUid User, ProtoId<CESkillPrototype> Spell);

/// <summary>
/// On a player choosing a spell: the action the choice menu was opened by.
/// </summary>
[RegisterComponent]
public sealed partial class CESpellChoiceComponent : Component
{
    [DataField]
    public EntityUid Action;
}
