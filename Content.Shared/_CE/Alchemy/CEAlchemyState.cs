using System.Numerics;
using Content.Shared._CE.Alchemy.Prototypes;
using Content.Shared._CE.Alchemy.World;
using Content.Shared.Chemistry.Reagent;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Alchemy;

/// <summary>
/// Working state of a recipe replay. Not stored anywhere: it is rebuilt from the recipe on every analysis.
/// </summary>
public struct CEAlchemyState
{
    /// <summary>
    /// Current marker position on the brewing map (already an average, not a sum).
    /// </summary>
    public Vector2 Pos;

    /// <summary>
    /// Units of carriers poured so far.
    /// </summary>
    public float Carriers;

    /// <summary>
    /// Whole volume poured so far, inert reagents and water included.
    /// </summary>
    public float Volume;

    /// <summary>
    /// Sum of amount * alchemy power over all poured reagents.
    /// </summary>
    public float Power;

    /// <summary>
    /// Sum of amount * <c>perShare</c> over all poured reagents that tune the mixture.
    /// </summary>
    public float TuneSum;

    /// <summary>
    /// Tuning from -1 (weaker and longer) to +1 (stronger and shorter): depends on shares in the volume,
    /// not on the batch size or the pour order.
    /// </summary>
    public readonly float Tune => Volume > 0 ? Math.Clamp(TuneSum / Volume, -1f, 1f) : 0f;

    /// <summary>
    /// Strength multiplier of the tuning, 2^(3 * Tune). The mixture is metabolized faster by the same factor,
    /// so strength times duration stays constant.
    /// </summary>
    public readonly float Multiplier => MathF.Pow(2f, 3f * Tune);

    /// <summary>
    /// Distance from every zone center to the closest point of the marker path.
    /// Empty while the marker has not been touched by any alchemy effect.
    /// </summary>
    public Dictionary<ProtoId<CEAlchemyZonePrototype>, float> ZoneDistances;
}

/// <summary>
/// What an alchemy effect knows about the step it is applied for.
/// </summary>
public readonly record struct CEAlchemyApplyArgs(ProtoId<ReagentPrototype> Reagent, float Amount, CEAlchemySystem System);
