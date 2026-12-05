using Content.Shared._CE.Farming;
using Content.Shared._CE.Farming.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Destructible;
using Content.Shared.Rejuvenate;
using Robust.Shared.Analyzers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._CE.Farming;

public sealed partial class CEFarmingSystem : CESharedFarmingSystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;
    [Dependency] private SharedDestructibleSystem _destructible = default!;

    [Dependency] private EntityQuery<CEPlantUpdateRateComponent> _updateRateQuery = default!;

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<CEPlantComponent> plant, ref MapInitEvent args)
    {
        var newTime = _random.NextFloat(GetUpdateInterval(plant));
        plant.Comp.NextUpdateTime = _timing.CurTime + TimeSpan.FromSeconds(newTime);

        if (plant.Comp.RandomGrowthLevel)
            AffectGrowth(plant, _random.NextFloat(0f, 1f));

        UpdateGrownAppearance(plant); // plants mapped as already grown never change their growth
    }

    [SubscribeLocalEvent]
    private void OnRootedMapInit(Entity<CEPlantRootedComponent> plant, ref MapInitEvent args)
    {
        var proto = MetaData(plant).EntityPrototype;
        if (proto is null)
            return;

        if (!CanPlant(proto.ID, Transform(plant).Coordinates, plant))
            QueueDel(plant);
    }

    [SubscribeLocalEvent]
    private void OnAnchorStateChanged(Entity<CEPlantRootedComponent> ent, ref AnchorStateChangedEvent args)
    {
        if (!args.Anchored)
            _destructible.DestroyEntity(ent.Owner);
    }

    [SubscribeLocalEvent]
    private void OnRejuvenate(Entity<CEPlantComponent> ent, ref RejuvenateEvent args)
    {
        AffectEnergy(ent, ent.Comp.EnergyMax - ent.Comp.Energy);
        AffectResource(ent, ent.Comp.ResourceMax - ent.Comp.Resource);
        AffectGrowth(ent, 1f - ent.Comp.GrowthLevel);

        if (!PlantProducingQuery.TryComp(ent, out var producing))
            return;

        foreach (var entry in producing.GatherKeys.Values)
        {
            entry.Growth = 1f;
        }

        Dirty(ent, producing);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<CEPlantComponent>();
        while (query.MoveNext(out var uid, out var plant))
        {
            if (_timing.CurTime <= plant.NextUpdateTime)
                continue;

            plant.NextUpdateTime = _timing.CurTime + TimeSpan.FromSeconds(GetUpdateInterval((uid, plant)));

            var ev = new CEPlantUpdateEvent((uid, plant));
            RaiseLocalEvent(uid, ev);

            var ev2 = new CEAfterPlantUpdateEvent((uid, plant));
            RaiseLocalEvent(uid, ev2);
        }
    }

    /// <summary>
    /// Seconds between the updates of this plant.
    /// </summary>
    private float GetUpdateInterval(Entity<CEPlantComponent> plant)
    {
        if (!_updateRateQuery.TryComp(plant, out var rate))
            return plant.Comp.UpdateFrequency;

        return plant.Comp.UpdateFrequency / rate.Multiplier;
    }
}
