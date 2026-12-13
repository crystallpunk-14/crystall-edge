using Content.Shared._CE.Murk;
using Content.Shared._CE.Murk.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.EntityEffect.Effects;

/// <summary>
/// Shifts the murk dissolution level of the target. Negative values restore it.
/// Does nothing to targets without <see cref="CEMurkDissolvingComponent"/>.
/// </summary>
public sealed partial class MurkDissolve : CEEntityEffectBase<MurkDissolve>
{
    /// <summary>
    /// Dissolution level added to the target, in the 0..1 range. Negative removes dissolution.
    /// </summary>
    [DataField]
    public float Amount = 0.1f;

    /// <summary>
    /// <see cref="Amount"/> becomes the level itself, ignoring dissolution modifiers.
    /// </summary>
    [DataField]
    public bool Set;

    /// <summary>
    /// <see cref="Amount"/> is added as is, without dissolution modifiers.
    /// </summary>
    [DataField]
    public bool IgnoreModifiers;

    /// <summary>
    /// Adding cannot raise the level above this. A level already higher stays as it is.
    /// </summary>
    [DataField]
    public float MaxLevel = 1f;

    public override string EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys) =>
        EntityEffectGuidebookText(prototype, entSys, 1f);

    public override string EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys, float power) =>
        Loc.GetString("ce-entity-effect-guidebook-murk-dissolve", ("amount", Math.Round((double) (Amount * power), 3)));
}

public sealed partial class CEMurkDissolveEffectSystem : CEEntityEffectSystem<MurkDissolve>
{
    [Dependency] private CESharedMurkSystem _murk = default!;

    protected override void Effect(ref CEEntityEffectEvent<MurkDissolve> args)
    {
        if (ResolveEffectEntity(args.Args, args.Effect.EffectTarget) is not { } entity)
            return;

        if (args.Effect.Set)
            _murk.SetDissolvedLevel(entity, args.Effect.Amount);
        else
            _murk.AddDissolved(entity, args.Effect.Amount * args.Args.Power, !args.Effect.IgnoreModifiers, args.Effect.MaxLevel);
    }
}
