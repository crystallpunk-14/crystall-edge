using Content.Shared._CE.Trade;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._CE.ResourceManager.Requirements;

[Serializable, NetSerializable]
public sealed partial class ProtoIdResource : CEResourceRequirement
{
    [DataField(required: true)]
    public EntProtoId ProtoId;

    [DataField]
    public int Count = 1;

    public override bool CheckRequirement(IEntityManager entManager,
        IPrototypeManager protoManager,
        HashSet<EntityUid> placedEntities)
    {
        var indexedIngredients = IndexIngredients(entManager, placedEntities);

        return indexedIngredients.TryGetValue(ProtoId, out var availableQuantity) && availableQuantity >= Count;
    }

    public override bool TryGetPieces(IPrototypeManager protoManager, out string name, out int count)
    {
        name = protoManager.TryIndex(ProtoId, out var indexedProto) ? indexedProto.Name : ProtoId;
        count = Count;
        return true;
    }

    public override int CountPieces(IEntityManager entManager, HashSet<EntityUid> placedEntities)
    {
        return IndexIngredients(entManager, placedEntities).GetValueOrDefault(ProtoId);
    }

    public override void PostCraft(IEntityManager entManager, IPrototypeManager protoManager, HashSet<EntityUid> placedEntities)
    {
        var requiredCount = Count;

        foreach (var placedEntity in placedEntities)
        {
            if (!entManager.TryGetComponent<MetaDataComponent>(placedEntity, out var metaData))
                continue;

            if (metaData.EntityPrototype is null)
                continue;

            var placedProto = metaData.EntityPrototype.ID;
            if (placedProto != ProtoId || requiredCount <= 0)
                continue;

            requiredCount--;
            entManager.DeleteEntity(placedEntity);
        }
    }

    public override double GetPrice(IEntityManager entManager,
        IPrototypeManager protoManager)
    {
        if (!protoManager.TryIndex(ProtoId, out var indexedProto))
            return 0;

        var priceSys = entManager.System<CEEconomySystem>();

        return priceSys.GetEstimatedPrice(indexedProto) * Count;
    }

    public override string GetRequirementTitle(IPrototypeManager protoManager)
    {
        if (!protoManager.TryIndex(ProtoId, out var indexedProto))
            return "Error entity";

        return $"{indexedProto.Name} x{Count}";
    }

    public override string GetRequirementAmount()
    {
        return Count.ToString();
    }

    public override List<CEResourceIconLayer> GetRequirementIcon(IEntityManager entManager, IPrototypeManager protoManager)
    {
        return new List<CEResourceIconLayer> { CEResourceIconLayer.FromEntity(ProtoId) };
    }

    private Dictionary<EntProtoId, int> IndexIngredients(IEntityManager entManager, HashSet<EntityUid> ingredients)
    {
        var indexedIngredients = new Dictionary<EntProtoId, int>();

        foreach (var ingredient in ingredients)
        {
            if (!entManager.TryGetComponent<MetaDataComponent>(ingredient, out var metaData))
                continue;

            var protoId = metaData.EntityPrototype?.ID;
            if (protoId == null)
                continue;

            if (indexedIngredients.ContainsKey(protoId))
                indexedIngredients[protoId]++;
            else
                indexedIngredients[protoId] = 1;
        }

        return indexedIngredients;
    }
}
