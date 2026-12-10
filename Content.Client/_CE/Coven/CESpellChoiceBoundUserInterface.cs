using Content.Client.UserInterface.Controls;
using Content.Shared._CE.Coven;
using Content.Shared._CE.Skill;
using Content.Shared._CE.Skill.Prototypes;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;

namespace Content.Client._CE.Coven;

[UsedImplicitly]
public sealed class CESpellChoiceBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private SimpleRadialMenu? _menu;

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is not CESpellChoiceState choice)
            return;

        var skills = EntMan.System<CESharedSkillSystem>();
        var options = new List<RadialMenuOptionBase>();
        foreach (var spell in choice.Spells)
        {
            var option = new RadialMenuActionOption<ProtoId<CESkillPrototype>>(Choose, spell)
            {
                ToolTip = skills.GetSkillName(spell),
            };

            if (skills.GetSkillIcon(spell) is { } icon)
                option.IconSpecifier = RadialMenuIconSpecifier.With(icon);

            options.Add(option);
        }

        _menu?.Close();
        _menu = this.CreateWindow<SimpleRadialMenu>();
        _menu.Track(Owner);
        _menu.SetButtons(options);
        _menu.OpenOverMouseScreenPosition();
    }

    private void Choose(ProtoId<CESkillPrototype> spell)
    {
        SendMessage(new CESpellChoiceMessage(spell));
    }
}
