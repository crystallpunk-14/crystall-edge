using Content.Shared._CE.Farming.Components;
using Content.Shared._CE.Skill;
using Content.Shared._CE.Skill.Components;
using Robust.Shared.Analyzers;

namespace Content.Server._CE.Farming;

/// <summary>
/// Teaches the planter the skills of <see cref="CEPlantGrantSkillsComponent"/> for as long as the plant has it.
/// </summary>
public sealed partial class CEPlantGrantSkillsSystem : EntitySystem
{
    [Dependency] private CESharedSkillSystem _skill = default!;

    [SubscribeLocalEvent]
    private void OnStartup(Entity<CEPlantGrantSkillsComponent> ent, ref ComponentStartup args)
    {
        // Only planters able to know skills at all: a box learns nothing
        if (!TryComp<CEPlantPottedComponent>(ent, out var potted) || !HasComp<CESkillStorageComponent>(potted.Planter))
            return;

        ent.Comp.Receiver = potted.Planter;

        var descriptor = new CESkillDescriptor
        {
            NameEntity = MetaData(ent).EntityPrototype?.ID,
            Color = ent.Comp.Color,
        };

        foreach (var skill in ent.Comp.Skills)
        {
            if (_skill.TryAddSkill(potted.Planter, skill, force: true, descriptor: descriptor))
                ent.Comp.Granted.Add(skill);
        }
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<CEPlantGrantSkillsComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Receiver is not { } receiver || TerminatingOrDeleted(receiver))
            return;

        foreach (var skill in ent.Comp.Granted)
        {
            _skill.TryRemoveSkill(receiver, skill);
        }

        ent.Comp.Granted.Clear();
    }
}
