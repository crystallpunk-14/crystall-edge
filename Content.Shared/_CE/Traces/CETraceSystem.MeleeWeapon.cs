using Content.Shared._CE.MeleeWeapon;
using Content.Shared.Body.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Traces;

/// <summary>
/// Hidden traces of melee violence: a fight on the tile, a death, blood on a weapon.
/// The visible ones (blood, drags) come from the footprint events.
/// </summary>
public sealed partial class CETraceSystem
{
    [Dependency] private EntityQuery<BloodstreamComponent> _bloodstreamQuery = default!;

    private static readonly ProtoId<CETraceKindPrototype> StruggleKind = "Struggle";
    private static readonly ProtoId<CETraceKindPrototype> DeathKind = "Death";
    private static readonly ProtoId<CETraceKindPrototype> BloodyWeaponKind = "BloodyWeapon";

    /// <summary>
    /// A hit leaves a fight on the victim's tile, with the marks of the attacker.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnAttacked(EntityUid uid, MobStateComponent comp, CEAttackedEvent args)
    {
        if (args.Attacker == uid)
            return;

        LeaveTraceAt(StruggleKind, Transform(uid).Coordinates, args.Attacker);
    }

    /// <summary>
    /// A death stays on the tile for the whole round, with the marks of the dead.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnMobStateChanged(Entity<CETraceAuthorComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead)
            return;

        // A body abandoned by a dark vessel has black cracks instead of a death.
        if (_traceQuery.TryComp(ent, out var trace) && FindRecord(trace, BlackCracksKind, null) != null)
            return;

        LeaveTraceAt(DeathKind, Transform(ent).Coordinates, ent);
    }

    /// <summary>
    /// A weapon that drew blood keeps it, with the marks of the wounded. A swing without a weapon leaves nothing.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnAfterAttack(EntityUid uid, CETraceAuthorComponent comp, CEAfterAttackEvent args)
    {
        if (args.Weapon == uid)
            return;

        foreach (var target in args.Targets)
        {
            if (target == uid || !_bloodstreamQuery.TryComp(target, out var bloodstream) || bloodstream.BleedAmount <= 0)
                continue;

            LeaveTraceOn(BloodyWeaponKind, args.Weapon, target);
        }
    }
}
