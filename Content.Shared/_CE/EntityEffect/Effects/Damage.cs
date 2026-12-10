using Content.Shared._CE.ZLevels.Core;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Effects;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.EntityEffect.Effects;

/// <summary>
/// Deals vanilla typed damage to the resolved target entity via <see cref="DamageableSystem"/>.
/// </summary>
public sealed partial class Damage : CEEntityEffectBase<Damage>
{
    [DataField("damage", required: true)]
    public DamageSpecifier DamageSpec = new();

    [DataField]
    public bool IgnoreResistances;

    [DataField]
    public bool InterruptDoAfters = true;

    /// <summary>
    /// Whether to flash the target's sprite red when this effect deals damage.
    /// </summary>
    [DataField]
    public bool ColorFlash = true;

    public override string EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys) =>
        EntityEffectGuidebookText(prototype, entSys, 1f);

    public override string EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys, float power)
    {
        var parts = new List<string>();
        foreach (var (type, amount) in DamageSpec.DamageDict)
        {
            if (amount == 0)
                continue;

            var typeName = prototype.TryIndex(type, out var typeProto) ? typeProto.LocalizedName : type.Id;
            parts.Add(Loc.GetString("ce-entity-effect-guidebook-damage-entry", ("amount", Math.Round((double) (MathF.Abs(amount.Float()) * power), 1)), ("type", typeName)));
        }

        if (parts.Count == 0)
            return base.EntityEffectGuidebookText(prototype, entSys);

        return Loc.GetString("ce-entity-effect-guidebook-damage", ("damages", string.Join(", ", parts)));
    }
}

public sealed partial class CEDamageEffectSystem : CEEntityEffectSystem<Damage>
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedColorFlashEffectSystem _colorFlash = default!;

    protected override void Effect(ref CEEntityEffectEvent<Damage> args)
    {
        if (ResolveEffectEntity(args.Args, args.Effect.EffectTarget) is not { } entity)
            return;

        var damage = args.Effect.DamageSpec * args.Args.Power;

        var outgoingEv = new CEGetOutgoingDamageEvent(args.Args.Used, entity, damage, args.Args.Melee);
        RaiseLocalEvent(args.Args.Source, outgoingEv);
        damage = outgoingEv.Damage;

        var dealt = _damageable.TryChangeDamage(
            entity,
            damage,
            args.Effect.IgnoreResistances,
            args.Effect.InterruptDoAfters,
            origin: args.Args.Source);

        if (dealt && args.Effect.ColorFlash)
        {
            var filter = CEFilter.ZPvsExcept(args.Args.Source, EntityManager);
            _colorFlash.RaiseEffect(Color.Red, new List<EntityUid> { entity }, filter);
        }
    }
}

/// <summary>
/// Raised on the attacker right before a <see cref="Damage"/> effect deals its damage, so buffs can
/// change it. <see cref="Used"/> is what the attack was made with - the attacker itself for
/// unarmed attacks. Relayed to status effects.
/// </summary>
public sealed class CEGetOutgoingDamageEvent(EntityUid? used, EntityUid target, DamageSpecifier damage, bool melee = false) : EntityEventArgs
{
    /// <summary>
    /// Whether the damage comes from a melee swing of a CE weapon, the attacker's own body included.
    /// </summary>
    public readonly bool Melee = melee;

    public readonly EntityUid? Used = used;
    public readonly EntityUid Target = target;
    public DamageSpecifier Damage = damage;
}
