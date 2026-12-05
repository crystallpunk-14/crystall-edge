using Content.Shared._CE.Skill.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Farming.Components;

/// <summary>
/// While present on a potted plant, the planter knows these skills. To grant them only when the plant is grown,
/// add this through <see cref="CEPlantGrownComponentsComponent"/>.
/// </summary>
[RegisterComponent]
public sealed partial class CEPlantGrantSkillsComponent : Component
{
    [DataField(required: true)]
    public List<ProtoId<CESkillPrototype>> Skills = new();

    /// <summary>
    /// Color of the skill source badge
    /// </summary>
    [DataField]
    public Color Color = Color.FromHex("#8fbf3f");

    /// <summary>
    /// Who received the skills
    /// </summary>
    [DataField]
    public EntityUid? Receiver;

    /// <summary>
    /// Skills this plant actually taught: those known before are not taken away.
    /// </summary>
    [DataField]
    public List<ProtoId<CESkillPrototype>> Granted = new();
}
