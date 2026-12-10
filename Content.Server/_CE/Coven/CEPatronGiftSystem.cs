using Content.Shared._CE.Coven;
using Content.Shared._CE.Skill;
using Content.Shared._CE.Skill.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Coven;

/// <summary>
/// Opens the spell choice menu and handles <see cref="CEPatronGiftActionComponent"/>.
/// </summary>
public sealed partial class CEPatronGiftSystem : EntitySystem
{
    [Dependency] private CESharedSkillSystem _skill = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    [SubscribeLocalEvent]
    private void OnGiftAction(CEPatronGiftActionEvent args)
    {
        if (args.Handled || !TryComp<CEPatronGiftActionComponent>(args.Action, out var gift))
            return;

        OpenChoice(args.Performer, args.Action, gift.Spells);
        args.Handled = true;
    }

    /// <summary>
    /// Shows the menu to <paramref name="user"/>; the pick comes back as <see cref="CESpellChoiceMessage"/>.
    /// </summary>
    public void OpenChoice(EntityUid user, EntityUid action, List<ProtoId<CESkillPrototype>> spells)
    {
        EnsureComp<CESpellChoiceComponent>(user).Action = action;

        _ui.SetUi(user, CESpellChoiceUiKey.Key, new InterfaceData("CESpellChoiceBoundUserInterface"));
        _ui.OpenUi(user, CESpellChoiceUiKey.Key, user);
        _ui.SetUiState(user, CESpellChoiceUiKey.Key, new CESpellChoiceState(spells));
    }

    [SubscribeLocalEvent]
    private void OnChoiceMessage(Entity<CESpellChoiceComponent> ent, ref CESpellChoiceMessage args)
    {
        if (args.Actor != ent.Owner || TerminatingOrDeleted(ent.Comp.Action))
            return;

        _ui.CloseUi(ent.Owner, CESpellChoiceUiKey.Key);

        var chosen = new CESpellChosenEvent(ent.Owner, args.Spell);
        RaiseLocalEvent(ent.Comp.Action, ref chosen);
    }

    [SubscribeLocalEvent]
    private void OnGiftChosen(Entity<CEPatronGiftActionComponent> ent, ref CESpellChosenEvent args)
    {
        if (ent.Comp.Spells.Contains(args.Spell) && _skill.TryAddSkill(args.User, args.Spell))
            _skill.TryRemoveSkill(args.User, ent.Comp.Skill);
    }
}
