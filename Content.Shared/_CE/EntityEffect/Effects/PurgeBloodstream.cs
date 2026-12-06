using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.EntityEffect.Effects;

/// <summary>
/// Flushes every reagent except blood out of the target's bloodstream, medicine included.
/// The reagent in <see cref="Excluded"/> stays so the effect can keep working while it metabolizes.
/// </summary>
public sealed partial class PurgeBloodstream : CEEntityEffectBase<PurgeBloodstream>
{
    /// <summary>
    /// How many units of each reagent are flushed at power 1.
    /// </summary>
    [DataField(required: true)]
    public FixedPoint2 Rate;

    /// <summary>
    /// The reagent that is not flushed, usually the one carrying this effect.
    /// </summary>
    [DataField]
    public ProtoId<ReagentPrototype>? Excluded;

    public override string EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys) =>
        Loc.GetString("ce-entity-effect-guidebook-purge-bloodstream");
}

public sealed partial class CEPurgeBloodstreamSystem : CEEntityEffectSystem<PurgeBloodstream>
{
    [Dependency] private BloodstreamSystem _bloodstream = default!;

    protected override void Effect(ref CEEntityEffectEvent<PurgeBloodstream> args)
    {
        if (ResolveEffectEntity(args.Args, args.Effect.EffectTarget) is not { } entity)
            return;

        _bloodstream.FlushChemicals(entity, args.Effect.Rate * args.Args.Power, args.Effect.Excluded);
    }
}
