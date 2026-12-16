using Content.Shared._CE.EntityEffect;
using Content.Shared._CE.Farming.Components;
using Robust.Shared.Analyzers;
using Robust.Shared.Map.Components;

namespace Content.Server._CE.Farming;

public sealed partial class CEFarmingSystem
{

    [SubscribeLocalEvent]
    private void OnGroundUpdate(Entity<CEPlantRootedComponent> ent, ref CEPlantUpdateEvent args)
    {
        var xform = Transform(ent);
        var map =xform.MapUid;
        if (!TryComp<MapGridComponent>(map, out var gridComp))
            return;

        var position = xform.Coordinates;

        var plant = args.Plant.Comp;

        if (ent.Comp.CachedResource is null) //Check current tile and cache resource gathering level
        {
            var tileRef = MapSystem.GetTileRef(map.Value, gridComp, position);
            var tile = Turf.GetContentTileDefinition(tileRef);

            if (!plant.SoilResourceGathering.TryGetValue(tile, out var resLevel))
                ent.Comp.CachedResource = 0;
            else
                ent.Comp.CachedResource = resLevel;
        }

        AffectResource(args.Plant, ent.Comp.CachedResource.Value);
    }

    [SubscribeLocalEvent]
    private void OnTakeEnergyFromLight(Entity<CEPlantEnergyFromLightComponent> regeneration, ref CEPlantUpdateEvent args)
    {
        if (!LightLevel.TryGetLightLevel(regeneration, out var level))
            return;

        var comp = regeneration.Comp;
        var factor = comp.Inverted
            ? level > comp.MaxLevel ? 0f : 1f - level
            : level < comp.MinLevel ? 0f : level;

        AffectEnergy(args.Plant, comp.Energy * factor);
    }

    [SubscribeLocalEvent]
    private void OnTakeEnergyFromCondition(Entity<CEPlantEnergyFromConditionComponent> ent, ref CEPlantUpdateEvent args)
    {
        var conditionArgs = PlantConditionArgs(ent);
        foreach (var condition in ent.Comp.Conditions)
        {
            if (!condition.Passes(conditionArgs))
                return;
        }

        AffectEnergy(args.Plant, ent.Comp.Energy);
    }

    [SubscribeLocalEvent]
    private void OnPlantMetabolizing(Entity<CEPlantMetabolizerComponent> ent, ref CEPlantUpdateEvent args)
    {
        if (!_solutionContainer.TryGetSolution(args.Plant.Owner, ent.Comp.Solution, out var soln, out _))
            return;

        var splitted = _solutionContainer.SplitSolution(soln.Value, ent.Comp.SolutionPerUpdate);
        foreach (var reagent in splitted)
        {
            if (!ent.Comp.Metabolization.TryGetValue(reagent.Reagent.ToString(), out var effects))
                continue;

            var reagentPercentage = (float)(reagent.Quantity / ent.Comp.SolutionPerUpdate);
            var effectArgs = new CEEntityEffectArgs(
                EntityManager,
                Source: args.Plant.Owner,
                Used: null,
                Angle: default,
                Speed: 0f,
                Target: args.Plant.Owner,
                Position: null,
                Power: reagentPercentage,
                Data: reagent.Reagent.Data);

            foreach (var effect in effects)
            {
                effect.Effect(effectArgs);
            }
        }
    }

    [SubscribeLocalEvent]
    private void OnPlantProducing(Entity<CEPlantProducingComponent> ent, ref CEAfterPlantUpdateEvent args)
    {
        var plant = args.Plant.Comp;

        if (plant.GrowthLevel < 1) //We dont grow fruits before fully grown plant
            return;

        foreach (var (key, entry) in ent.Comp.GatherKeys)
        {
            var energyCost = entry.EnergyCost * entry.GrowthPerUpdate;
            var resourceCost = entry.ResourceCost * entry.GrowthPerUpdate;
            if (plant.Energy < energyCost)
                continue;

            if (plant.Resource < resourceCost)
                continue;

            if (entry.Growth >= 1)
                continue;

            AffectEnergy(args.Plant, -energyCost);
            AffectResource(args.Plant, -resourceCost);

            entry.Growth = MathF.Min(entry.Growth + entry.GrowthPerUpdate, 1);
            Dirty(ent);
        }
    }

    [SubscribeLocalEvent]
    private void OnPlantGrowing(Entity<CEPlantGrowingComponent> growing, ref CEAfterPlantUpdateEvent args)
    {
        if (args.Plant.Comp.Energy < growing.Comp.EnergyCost)
            return;

        if (args.Plant.Comp.Resource < growing.Comp.ResourceCost)
            return;

        if (args.Plant.Comp.GrowthLevel >= 1)
            return;

        AffectEnergy(args.Plant, -growing.Comp.EnergyCost);
        AffectResource(args.Plant, -growing.Comp.ResourceCost);
        AffectGrowth(args.Plant, growing.Comp.GrowthPerUpdate);
    }
}
