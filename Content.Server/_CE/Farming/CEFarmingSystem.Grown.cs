using Content.Shared._CE.Farming;
using Content.Shared._CE.Farming.Components;
using Robust.Shared.Analyzers;

namespace Content.Server._CE.Farming;

public sealed partial class CEFarmingSystem
{
    [Dependency] private SharedAppearanceSystem _appearance = default!;

    [SubscribeLocalEvent]
    private void OnPlantGrowthChanged(Entity<CEPlantComponent> ent, ref CEPlantGrowthChangedEvent args)
    {
        UpdateGrownAppearance(ent);
    }

    private void UpdateGrownAppearance(Entity<CEPlantComponent> ent)
    {
        _appearance.SetData(ent, CEPlantStateVisuals.Grown, ent.Comp.GrowthLevel >= 1f);
    }

    [SubscribeLocalEvent]
    private void OnGrownComponentsMapInit(Entity<CEPlantGrownComponentsComponent> ent, ref MapInitEvent args)
    {
        UpdateGrownComponents(ent);
    }

    [SubscribeLocalEvent]
    private void OnGrownComponentsGrowthChanged(Entity<CEPlantGrownComponentsComponent> ent, ref CEPlantGrowthChangedEvent args)
    {
        UpdateGrownComponents(ent);
    }

    private void UpdateGrownComponents(Entity<CEPlantGrownComponentsComponent> ent)
    {
        if (!PlantQuery.TryComp(ent, out var plant))
            return;

        var grown = plant.GrowthLevel >= 1f;
        if (grown == ent.Comp.Applied)
            return;

        ent.Comp.Applied = grown;

        if (grown)
            EntityManager.AddComponents(ent, ent.Comp.Components);
        else
            EntityManager.RemoveComponents(ent, ent.Comp.Components);
    }
}
