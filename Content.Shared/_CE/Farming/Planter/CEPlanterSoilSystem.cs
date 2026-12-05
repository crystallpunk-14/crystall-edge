namespace Content.Shared._CE.Farming.Planter;

/// <summary>
/// A soil planter only accepts plants able to root in its tile.
/// </summary>
public sealed partial class CEPlanterSoilSystem : EntitySystem
{
    [Dependency] private CESharedFarmingSystem _farming = default!;

    [SubscribeLocalEvent]
    private void OnPlantAttempt(Entity<CEPlanterSoilComponent> ent, ref CEPlanterPlantAttemptEvent args)
    {
        if (!_farming.AcceptsSoil(args.Plant.Comp, ent.Comp.Tile))
            args.CancelReason = "ce-planter-wrong-soil";
    }
}
