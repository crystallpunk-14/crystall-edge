using Content.Shared._CE.Farming;
using Content.Shared._CE.Farming.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Destructible;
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

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<CEPlantComponent> plant, ref MapInitEvent args)
    {
        var newTime = _random.NextFloat(plant.Comp.UpdateFrequency);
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

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<CEPlantComponent>();
        while (query.MoveNext(out var uid, out var plant))
        {
            if (_timing.CurTime <= plant.NextUpdateTime)
                continue;

            plant.NextUpdateTime = _timing.CurTime + TimeSpan.FromSeconds(plant.UpdateFrequency);

            var ev = new CEPlantUpdateEvent((uid, plant));
            RaiseLocalEvent(uid, ev);

            var ev2 = new CEAfterPlantUpdateEvent((uid, plant));
            RaiseLocalEvent(uid, ev2);
        }
    }
}
