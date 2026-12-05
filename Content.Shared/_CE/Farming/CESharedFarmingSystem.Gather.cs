using Content.Shared._CE.Farming.Components;
using Content.Shared.Destructible;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Rounding;
using Robust.Shared.Analyzers;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared._CE.Farming;

public abstract partial class CESharedFarmingSystem
{

    [SubscribeLocalEvent]
    private void OnGatherableInteract(Entity<CEPlantGatherOnInteractComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        if (!PlantProducingQuery.TryComp(ent, out var producing))
            return;

        if (_whitelist.IsWhitelistFailOrNull(ent.Comp.ToolWhitelist, args.Used))
            return;

        if (!CanHarvestPlant((ent, producing), ent.Comp.GatherKeys))
            return;

        var doAfterArgs =
            new DoAfterArgs(EntityManager,
                args.User,
                ent.Comp.GatherDelay,
                new CEPlantGatherDoAfterEvent(ent.Comp.GatherKeys),
                ent,
                target: GetHarvestTarget(ent),
                used: args.Used)
            {
                BreakOnDamage = true,
                BlockDuplicate = false,
                CancelDuplicate = false,
                BreakOnMove = true,
                BreakOnHandChange = true,
            };

        if (_net.IsServer) //For some reason we have sound spamming here. PlayPredicted dont work, idk why
            _audio.PlayPvs(ent.Comp.GatherSound, Transform(ent).Coordinates);

        args.Handled = _doAfter.TryStartDoAfter(doAfterArgs);
    }

    [SubscribeLocalEvent]
    private void OnGatherDoAfter(Entity<CEPlantGatherOnInteractComponent> ent, ref CEPlantGatherDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        if (!PlantProducingQuery.TryComp(ent, out var producing))
            return;

        if (!_timing.IsFirstTimePredicted)
            return;

        args.Handled = true;

        HarvestPlant((ent, producing), args.GatherKeys, null, out _);
    }

    /// <summary>
    /// Harvesting a potted plant requires staying next to its planter.
    /// </summary>
    private EntityUid? GetHarvestTarget(EntityUid plant)
    {
        return CompOrNull<CEPlantPottedComponent>(plant)?.Planter;
    }

    /// <summary>
    /// Scatters the harvest around the plant, or around whatever holds it. Server only.
    /// </summary>
    private void SpawnProduce(EntityUid plant, EntProtoId proto, int count, float offset, HashSet<EntityUid>? result = null)
    {
        if (!_net.IsServer)
            return;

        var pos = _transform.GetMoverCoordinates(plant);

        for (var i = 0; i < count; i++)
        {
            var spawned = SpawnAtPosition(proto, pos.Offset(_random.NextVector2(offset)));
            _transform.SetLocalRotation(spawned, _random.NextAngle());
            result?.Add(spawned);
        }
    }

    /// <summary>
    /// Checks whether it is possible to harvest the plant using any of the specified methods.
    /// </summary>
    private bool CanHarvestPlant(Entity<CEPlantProducingComponent> ent, HashSet<string> gatherKeys, CEPlantComponent? plantComponent = null)
    {
        if (!PlantQuery.Resolve(ent, ref plantComponent))
            return false;

        var canHarvest = false;
        foreach (var gatherKey in gatherKeys)
        {
            if (!ent.Comp.GatherKeys.TryGetValue(gatherKey, out var entry))
                continue;

            var produceCount = ContentHelpers.RoundToEqualLevels(entry.Growth, 1, entry.MaxProduce + 1);

            if (produceCount == 0)
                continue;

            canHarvest = true;
        }

        return canHarvest;
    }

    /// <summary>
    /// We extract all resources of the specified types from the plant.
    /// </summary>
    public void HarvestPlant(Entity<CEPlantProducingComponent> ent,
        HashSet<string> gatherKeys,
        CEPlantComponent? plantComponent,
        out HashSet<EntityUid> result)
    {
        result = new();

        if (!Resolve(ent.Owner, ref plantComponent))
            return;

        foreach (var gatherKey in gatherKeys)
        {
            DebugTools.Assert(ent.Comp.GatherKeys.ContainsKey(gatherKey)); //Just for sure

            var entry = ent.Comp.GatherKeys[gatherKey];

            var produceCount = ContentHelpers.RoundToEqualLevels(entry.Growth, 1, entry.MaxProduce + 1);

            if (produceCount == 0)
                continue;

            SpawnProduce(ent, entry.Result, produceCount, _random.NextFloat(ent.Comp.GatherOffset), result);

            entry.Growth = 0;
        }
        Dirty(ent);
    }
}

[Serializable, NetSerializable]
public sealed partial class CEPlantGatherDoAfterEvent: DoAfterEvent
{
    public HashSet<string> GatherKeys;

    public CEPlantGatherDoAfterEvent(HashSet<string> gatherKeys)
    {
        GatherKeys = gatherKeys;
    }

    public override DoAfterEvent Clone() => this;
}
