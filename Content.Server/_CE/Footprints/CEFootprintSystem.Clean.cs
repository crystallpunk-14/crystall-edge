using Content.Shared.FixedPoint;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Server._CE.Footprints;

/// <summary>
/// Washing footprints away with a cleaning reagent.
/// </summary>
public sealed partial class CEFootprintSystem
{
    /// <summary>
    /// Deletes footprints on the tile, each one costs <paramref name="cost"/> of the reagent.
    /// </summary>
    /// <returns>How much reagent was spent.</returns>
    public FixedPoint2 CleanFootprints(TileRef tile, FixedPoint2 volume, FixedPoint2 cost)
    {
        if (volume < cost || !_gridQuery.TryComp(tile.GridUid, out var grid))
            return FixedPoint2.Zero;

        if (!CollectFootprints((tile.GridUid, grid), tile.GridIndices))
            return FixedPoint2.Zero;

        var spent = FixedPoint2.Zero;
        foreach (var footprint in _tileFootprints)
        {
            if (spent + cost > volume)
                break;

            Del(footprint);
            spent += cost;
        }

        _tileFootprints.Clear();
        return spent;
    }
}
