using Content.Shared._CE.Farming.Components;

namespace Content.Shared._CE.Farming.Planter;

/// <summary>
/// Shared so the client knows which seeds a soil planter refuses.
/// </summary>
public sealed partial class CEPlanterSoilSystem : EntitySystem
{
    [Dependency] private IComponentFactory _compFactory = default!;
    [Dependency] private CESharedFarmingSystem _farming = default!;

    [SubscribeLocalEvent]
    private void OnPlantAttempt(Entity<CEPlanterSoilComponent> ent, ref CEPlanterPlantAttemptEvent args)
    {
        if (args.Plant.TryComp<CEPlantComponent>(out var plant, _compFactory)
            && !_farming.AcceptsSoil(plant, ent.Comp.Tile))
            args.CancelReason = "ce-planter-wrong-soil";
    }
}
