using Content.Shared.Chemistry.Reaction;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Robust.Shared.Map;

namespace Content.Server._CE.Footprints;

/// <summary>
/// Washes footprints off the tile.
/// </summary>
[DataDefinition]
public sealed partial class CEFootprintCleanTileReaction : ITileReaction
{
    /// <summary>
    /// How much reagent it costs to wash away one footprint.
    /// </summary>
    [DataField]
    public FixedPoint2 CleanCost = FixedPoint2.New(0.25f);

    public FixedPoint2 TileReact(TileRef tile,
        ReagentPrototype reagent,
        FixedPoint2 reactVolume,
        IEntityManager entityManager,
        List<ReagentData>? data = null)
    {
        return entityManager.System<CEFootprintSystem>().CleanFootprints(tile, reactVolume, CleanCost);
    }
}
