using System.Numerics;
using Content.Shared.Projectiles;
using Content.Shared.Throwing;
using Robust.Shared.Containers;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;

namespace Content.Server._CE.Projectiles;

/// <summary>
/// Turns a shot arrow back into an ordinary item once it is put into any container, even mid-flight.
/// Otherwise it stays in flight after being taken out: conveyors ignore it and it hurts whoever walks into it.
/// </summary>
public sealed partial class CEProjectileGroundingSystem : EntitySystem
{
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private ThrownItemSystem _thrown = default!;

    [SubscribeLocalEvent]
    private void OnInserted(Entity<ProjectileComponent> ent, ref EntGotInsertedIntoContainerMessage args)
    {
        // Only items that were actually shot, not bullets or arrows that are already at rest
        if (!ent.Comp.OnlyCollideWhenShot || ent.Comp.Weapon is null)
            return;

        // Without a weapon the item no longer counts as shot, so it deals no damage
        ent.Comp.Weapon = null;
        ent.Comp.Shooter = null;
        ent.Comp.ProjectileSpent = false;
        Dirty(ent, ent.Comp);

        if (TryComp<ThrownItemComponent>(ent, out var thrown))
            _thrown.StopThrow(ent, thrown);

        if (!TryComp<PhysicsComponent>(ent, out var physics))
            return;

        _physics.SetLinearVelocity(ent, Vector2.Zero, body: physics);
        _physics.SetAngularVelocity(ent, 0f, body: physics);
        _physics.SetBodyStatus(ent, physics, BodyStatus.OnGround);
    }
}
