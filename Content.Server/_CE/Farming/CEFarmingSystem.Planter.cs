using Content.Shared._CE.Farming.Components;
using Content.Shared._CE.Farming.Planter;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Robust.Shared.Analyzers;
using Robust.Shared.Containers;

namespace Content.Server._CE.Farming;

public sealed partial class CEFarmingSystem
{
    [Dependency] private SatiationSystem _satiation = default!;

    [SubscribeLocalEvent]
    private void OnPottedUpdate(Entity<CEPlantPottedComponent> ent, ref CEPlantUpdateEvent args)
    {
        var ev = new CEPlanterResourceEvent(args.Plant);
        RaiseLocalEvent(ent.Comp.Planter, ref ev);
    }

    [SubscribeLocalEvent]
    private void OnPottedRemoved(Entity<CEPlantPottedComponent> ent, ref EntGotRemovedFromContainerMessage args)
    {
        if (!TerminatingOrDeleted(ent))
            QueueDel(ent);
    }

    [SubscribeLocalEvent]
    private void OnSoilPlanterResource(Entity<CEPlanterSoilComponent> ent, ref CEPlanterResourceEvent args)
    {
        if (args.Plant.Comp.SoilResourceGathering.TryGetValue(ent.Comp.Tile, out var resource))
            AffectResource(args.Plant, resource);
    }

    [SubscribeLocalEvent]
    private void OnSatiationPlanterResource(Entity<CEPlanterSatiationComponent> ent, ref CEPlanterResourceEvent args)
    {
        if (!TryComp<SatiationComponent>(ent, out var satiation))
            return;

        var plant = args.Plant.Comp;
        var amount = MathF.Min(ent.Comp.ResourcePerUpdate, plant.ResourceMax - plant.Resource);
        if (amount <= 0)
            return;

        // Spends down to zero and never stops the growth.
        _satiation.ModifyValue((ent, satiation), SatiationSystem.Hunger, -amount * ent.Comp.HungerPerResource);
        _satiation.ModifyValue((ent, satiation), SatiationSystem.Thirst, -amount * ent.Comp.ThirstPerResource);
        AffectResource(args.Plant, amount);
    }
}
