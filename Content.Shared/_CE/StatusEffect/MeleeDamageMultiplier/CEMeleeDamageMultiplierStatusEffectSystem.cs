using Content.Shared._CE.Animation.Item.Components;
using Content.Shared._CE.EntityEffect.Effects;
using Content.Shared.StatusEffectNew;
using Content.Shared.Whitelist;

namespace Content.Shared._CE.StatusEffect.MeleeDamageMultiplier;

public sealed partial class CEMeleeDamageMultiplierStatusEffectSystem : EntitySystem
{
    [Dependency] private EntityWhitelistSystem _whitelist = default!;

    [SubscribeLocalEvent]
    private void OnOutgoingDamage(Entity<CEMeleeDamageMultiplierStatusEffectComponent> ent,
        ref StatusEffectRelayedEvent<CEGetOutgoingDamageEvent> args)
    {
        // A melee hit is dealt with a CE weapon, the attacker's body included. Projectiles and spells are not.
        if (!HasComp<CEWeaponComponent>(args.Args.Used) ||
            _whitelist.IsWhitelistFail(ent.Comp.Whitelist, args.Args.Target))
        {
            return;
        }

        args.Args.Damage *= ent.Comp.Multiplier;
    }
}
