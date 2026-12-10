using Content.Shared._CE.Skill.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Coven;

/// <summary>
/// Turns a paper into a contract written by <see cref="CESoulContractActionComponent"/>.
/// Who signed it is read from <see cref="Content.Shared._CE.Paper.CEPaperSignaturesComponent"/>.
/// </summary>
[RegisterComponent]
public sealed partial class CESoulContractComponent : Component
{
    [DataField]
    public ProtoId<CESkillPrototype>? Spell;

    [DataField]
    public EntityUid? Action;
}
