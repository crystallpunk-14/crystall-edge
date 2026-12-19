using Content.Shared.Maps;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.EntityEffect.Conditions;

/// <summary>
/// Passes when the floor under the entity or targeted position is one of <see cref="Tiles"/>.
/// </summary>
public sealed partial class TileIs : CEEntityConditionBase<TileIs>
{
    [DataField(required: true)]
    public List<ProtoId<ContentTileDefinition>> Tiles = new();

    protected override bool SupportsPosition => true;

    protected override bool CheckPosition(EntityCoordinates position, CEEntityEffectArgs args)
    {
        return args.EntityManager.System<CETileIsConditionSystem>().IsTile(position, Tiles);
    }
}

public sealed partial class CETileIsConditionSystem : CEEntityConditionSystem<TileIs>
{
    [Dependency] private ITileDefinitionManager _tileDefs = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    protected override void Condition(ref CEEntityConditionEvent<TileIs> args)
    {
        args.Result = IsTile(Transform(args.Entity).Coordinates, args.Condition.Tiles);
    }

    public bool IsTile(EntityCoordinates position, List<ProtoId<ContentTileDefinition>> tiles)
    {
        if (_transform.GetGrid(position) is not { } grid ||
            !TryComp<MapGridComponent>(grid, out var gridComp))
            return false;

        var typeId = _map.GetTileRef(grid, gridComp, position).Tile.TypeId;
        foreach (var tile in tiles)
        {
            if (_tileDefs[tile].TileId == typeId)
                return true;
        }

        return false;
    }
}
