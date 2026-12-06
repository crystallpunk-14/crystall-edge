using Content.Shared._CE.Alchemy.Data;
using Content.Shared._CE.Alchemy.World;
using Content.Shared.Chemistry.Reaction;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Robust.Shared.Map;

namespace Content.Shared._CE.Alchemy;

/// <summary>
/// Tile reaction of the alchemy mixture: analyzes the recipe carried by the reagent data and runs the tile effects
/// of every zone it hit. The volume given to a zone is multiplied by the zone strength.
/// </summary>
[DataDefinition]
public sealed partial class CEAlchemyTileReaction : ITileReaction
{
    public FixedPoint2 TileReact(TileRef tile,
        ReagentPrototype reagent,
        FixedPoint2 reactVolume,
        IEntityManager entityManager,
        List<ReagentData>? data = null)
    {
        var removed = FixedPoint2.Zero;
        if (data == null)
            return removed;

        var alchemy = entityManager.System<CEAlchemySystem>();

        foreach (var reagentData in data)
        {
            if (reagentData is not CEAlchemyData recipe)
                continue;

            foreach (var hit in alchemy.Analyze(recipe))
            {
                if (hit.Strength <= 0)
                    continue;

                foreach (var reaction in hit.Zone.TileEffects)
                {
                    var left = reactVolume - removed;
                    if (left <= FixedPoint2.Zero)
                        return removed;

                    var spent = reaction.TileReact(tile, reagent, left * hit.Strength, entityManager, data);

                    // The reaction spent a part of the strengthened volume, so the mixture pays it back divided by the strength.
                    removed += FixedPoint2.Min(left, spent / hit.Strength);
                }
            }
        }

        return removed;
    }
}
