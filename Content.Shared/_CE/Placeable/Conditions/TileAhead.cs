using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Placeable.Conditions;

/// <summary>
/// The tile the entity faces has no floor on any grid (a hole), or has floor if <see cref="Empty"/> is false.
/// </summary>
public sealed partial class TileAhead : CEPlacementCondition
{
    [DataField]
    public bool Empty = true;

    protected override LocId DefaultPopup => Empty ? "ce-placeable-no-hole-ahead" : "ce-placeable-no-floor-ahead";

    public override bool Check(IEntityManager entManager, CEPlacementTarget target)
    {
        var map = entManager.System<SharedMapSystem>();
        var ahead = map.GridTileToWorld(target.Grid, target.Grid.Comp, target.Tile + target.Direction.ToIntVec());

        var floor = map.TryFindGridAt(ahead, out var gridUid, out var grid)
                    && map.TryGetTileRef(gridUid, grid, ahead.Position, out var tileRef)
                    && !tileRef.Tile.IsEmpty;

        return floor != Empty;
    }
}
