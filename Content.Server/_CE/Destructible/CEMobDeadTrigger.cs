using Content.Server.Destructible;
using Content.Shared.Damage.Components;
using Content.Shared.Destructible;
using Content.Shared.Destructible.Thresholds.Triggers;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;

namespace Content.Server._CE.Destructible;

/// <summary>
/// Activates when the damage reaches the death threshold of the mob, so mobs that leave no corpse
/// keep their health only in MobThresholds, where health HUDs read it from.
/// </summary>
[DataDefinition]
public sealed partial class CEMobDeadTrigger : IThresholdTrigger
{
    public bool Reached(Entity<DamageableComponent> damageable, SharedDestructibleSystem system)
    {
        var destructible = (DestructibleSystem) system;
        var thresholds = destructible.EntityManager.System<MobThresholdSystem>();

        return thresholds.TryGetThresholdForState(damageable, MobState.Dead, out var dead)
               && system.Damageable.GetTotalDamage(damageable.AsNullable()) >= dead;
    }

    public int CompareTo(IThresholdTrigger? other)
    {
        return 0;
    }

    public bool Equals(IThresholdTrigger? other)
    {
        return other is CEMobDeadTrigger;
    }
}
