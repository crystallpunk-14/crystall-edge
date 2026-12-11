using Content.Shared.Body.Components;
using Content.Shared.Projectiles;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Traces;

/// <summary>
/// Traces of ranged violence: blood on an arrow or a bolt that hit a living target, and the gun that was fired.
/// </summary>
public sealed partial class CETraceSystem
{
    private static readonly ProtoId<CETraceKindPrototype> ShotKind = "Shot";

    /// <summary>
    /// A projectile that hits a body keeps its blood, with the marks of the wounded. The hit event comes before the
    /// damage is dealt, so any body with blood counts.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnProjectileHit(Entity<ProjectileComponent> ent, ref ProjectileHitEvent args)
    {
        if (!_bloodstreamQuery.HasComp(args.Target) || args.Damage.GetTotal() <= 0)
            return;

        LeaveTraceOn(BloodyWeaponKind, ent, args.Target);
    }

    /// <summary>
    /// A gun that was fired remembers the shooter.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnGunShot(Entity<GunComponent> ent, ref GunShotEvent args)
    {
        LeaveTraceOn(ShotKind, ent, args.User);
    }
}
