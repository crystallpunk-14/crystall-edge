using Content.Shared._CE.Farming.Components;
using Content.Shared._CE.Farming.Planter;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Robust.Shared.Analyzers;
using Robust.Shared.Containers;

namespace Content.Server._CE.Farming;

public sealed partial class CEFarmingSystem
{
    [Dependency] private CESharedPlanterSystem _planter = default!;
    [Dependency] private SatiationSystem _satiation = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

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

        if (!TrySpendSatiation(ent.Comp,
                (ent, satiation),
                amount * ent.Comp.HungerPerResource,
                amount * ent.Comp.ThirstPerResource))
            return;

        AffectResource(args.Plant, amount);
    }

    [SubscribeLocalEvent]
    private void OnPlantBoost(Entity<CEPlanterSatiationComponent> ent, ref CEPlantBoostActionEvent args)
    {
        if (args.Handled)
            return;

        if (!_planter.TryGetPlant(ent.Owner, out var plantUid) || !PlantQuery.TryComp(plantUid, out var plant))
        {
            _popup.PopupEntity(Loc.GetString("ce-planter-boost-no-plant"), ent, ent);
            return;
        }

        if (!TryComp<SatiationComponent>(ent, out var satiation)
            || !TrySpendSatiation(ent.Comp, (ent, satiation), ent.Comp.BoostHunger, ent.Comp.BoostThirst))
        {
            _popup.PopupEntity(Loc.GetString("ce-planter-boost-hungry"), ent, ent);
            return;
        }

        args.Handled = true;

        var target = new Entity<CEPlantComponent>(plantUid.Value, plant);
        AffectResource(target, ent.Comp.BoostResource);
        BoostPlant(target, ent.Comp.BoostMultiplier, ent.Comp.BoostDuration);
    }

    /// <summary>
    /// Takes hunger and thirst only if both stay above their thresholds.
    /// </summary>
    private bool TrySpendSatiation(CEPlanterSatiationComponent comp,
        Entity<SatiationComponent> ent,
        float hunger,
        float thirst)
    {
        if (!_satiation.IsValueInRange(ent, SatiationSystem.Hunger, above: comp.HungerThreshold, hypotheticalValueDelta: -hunger)
            || !_satiation.IsValueInRange(ent, SatiationSystem.Thirst, above: comp.ThirstThreshold, hypotheticalValueDelta: -thirst))
            return false;

        _satiation.ModifyValue(ent, SatiationSystem.Hunger, -hunger);
        _satiation.ModifyValue(ent, SatiationSystem.Thirst, -thirst);
        return true;
    }
}
