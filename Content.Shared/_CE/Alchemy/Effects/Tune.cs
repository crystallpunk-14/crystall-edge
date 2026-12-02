namespace Content.Shared._CE.Alchemy.Effects;

/// <summary>
/// Modifier: tunes the mixture by the share of the reagent in the recipe volume, see <see cref="CEAlchemyState.Tune"/>.
/// The marker is not touched.
/// </summary>
public sealed partial class Tune : CEAlchemyEffect
{
    /// <summary>
    /// Tuning of a recipe made of this reagent alone: negative makes effects weaker and longer,
    /// positive stronger and shorter.
    /// </summary>
    [DataField(required: true)]
    public float PerShare;

    public override void Apply(ref CEAlchemyState state, CEAlchemyApplyArgs args)
    {
        state.TuneSum += args.Amount * PerShare;
    }
}
