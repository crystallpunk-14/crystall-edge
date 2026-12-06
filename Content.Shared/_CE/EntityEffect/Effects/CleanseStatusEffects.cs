using Content.Shared._CE.Alchemy;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.EntityEffect.Effects;

/// <summary>
/// Shortens the remaining duration of every cleansable status effect (<see cref="CECleansableComponent"/>)
/// on the target by <see cref="Seconds"/> multiplied by the effect power. Never adds a status effect.
/// </summary>
public sealed partial class CleanseStatusEffects : CEEntityEffectBase<CleanseStatusEffects>
{
    /// <summary>
    /// How many seconds are taken from each cleansable status effect at power 1.
    /// </summary>
    [DataField(required: true)]
    public float Seconds;

    public override string EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys) =>
        EntityEffectGuidebookText(prototype, entSys, 1f);

    public override string EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys, float power)
    {
        return Loc.GetString("ce-entity-effect-guidebook-cleanse-status-effects",
            ("seconds", Math.Round(Seconds * power, 1)));
    }
}

public sealed partial class CECleanseStatusEffectsSystem : CEEntityEffectSystem<CleanseStatusEffects>
{
    [Dependency] private StatusEffectsSystem _statusEffect = default!;

    protected override void Effect(ref CEEntityEffectEvent<CleanseStatusEffects> args)
    {
        if (ResolveEffectEntity(args.Args, args.Effect.EffectTarget) is not { } entity)
            return;

        if (!_statusEffect.TryEffectsWithComp<CECleansableComponent>(entity, out var effects))
            return;

        var time = TimeSpan.FromSeconds(args.Effect.Seconds * args.Args.Power);
        foreach (var effect in effects)
        {
            if (MetaData(effect).EntityPrototype is not { } proto)
                continue;

            _statusEffect.TryRemoveTime(entity, proto.ID, time);
        }
    }
}
