using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.EntityEffect.Conditions;

/// <summary>
/// Passes when one of <see cref="Entities"/> is anchored on the tile of the entity or targeted position.
/// For floors made of entities rather than tiles, like water.
/// </summary>
public sealed partial class TileHasEntity : CEEntityConditionBase<TileHasEntity>
{
    [DataField(required: true)]
    public List<EntProtoId> Entities = new();

    protected override bool SupportsPosition => true;

    protected override bool CheckPosition(EntityCoordinates position, CEEntityEffectArgs args)
    {
        return args.EntityManager.System<CETileHasEntityConditionSystem>().HasEntity(position, Entities);
    }
}

public sealed partial class CETileHasEntityConditionSystem : CEEntityConditionSystem<TileHasEntity>
{
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    protected override void Condition(ref CEEntityConditionEvent<TileHasEntity> args)
    {
        args.Result = HasEntity(Transform(args.Entity).Coordinates, args.Condition.Entities);
    }

    public bool HasEntity(EntityCoordinates position, List<EntProtoId> entities)
    {
        if (_transform.GetGrid(position) is not { } grid ||
            !TryComp<MapGridComponent>(grid, out var gridComp))
            return false;

        var anchored = _map.GetAnchoredEntitiesEnumerator(grid, gridComp, _map.TileIndicesFor(grid, gridComp, position));
        while (anchored.MoveNext(out var uid))
        {
            if (MetaData(uid.Value).EntityPrototype is { } proto && entities.Contains(proto.ID))
                return true;
        }

        return false;
    }
}
