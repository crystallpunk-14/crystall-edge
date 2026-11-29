using System.Numerics;
using Content.Server.Power.EntitySystems;
using Content.Shared.Destructible;
using Content.Shared.Projectiles;
using Content.Shared.Stacks;
using Content.Shared.Throwing;
using Content.Shared.Verbs;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Timing;

namespace Content.Server._CE.Dispenser;

public sealed partial class CEDispenserSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedStackSystem _stack = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private SharedGunSystem _gun = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<CEDispenserComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var dispenser, out var xform))
        {
            if (_timing.CurTime < dispenser.NextThrowTime)
                continue;

            dispenser.NextThrowTime = _timing.CurTime + dispenser.Delay;

            if (!xform.Anchored || !this.IsPowered(uid, EntityManager))
                continue;

            Dispense((uid, dispenser), xform);
        }
    }

    private void Dispense(Entity<CEDispenserComponent> ent, TransformComponent xform)
    {
        if (!_container.TryGetContainer(ent, ent.Comp.ContainerId, out var container))
            return;

        if (container.ContainedEntities.Count == 0)
        {
            _audio.PlayPvs(ent.Comp.EmptySound, ent);
            return;
        }

        // Containers keep insertion order, so items leave in the order they were put in
        var item = container.ContainedEntities[0];

        if (TryComp<StackComponent>(item, out var stack) && stack.Count > 1)
        {
            if (_stack.Split((item, stack), 1, xform.Coordinates) is not { } split)
                return;

            item = split;
        }
        else if (!_container.Remove(item, container, destination: xform.Coordinates))
        {
            return;
        }

        Launch(ent, item, _transform.GetWorldRotation(xform).ToWorldVec());
        _audio.PlayPvs(ent.Comp.ShootSound, ent);
    }

    private void Launch(Entity<CEDispenserComponent> ent, EntityUid item, Vector2 direction)
    {
        // Arrows and bolts only deal damage when shot, so they fly until they hit something, ignoring the range
        if (TryComp<ProjectileComponent>(item, out var projectile) && projectile.OnlyCollideWhenShot)
        {
            _gun.ShootProjectile(item, direction, Vector2.Zero, ent);
            return;
        }

        _throwing.TryThrow(item, direction * ent.Comp.Range, ent.Comp.ThrowSpeed, compensateFriction: true, recoil: false);
    }

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<CEDispenserComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        foreach (var range in ent.Comp.AvailableRanges)
        {
            args.Verbs.Add(new Verb
            {
                Text = Loc.GetString("ce-dispenser-verb-range", ("range", range)),
                Category = VerbCategory.CEDeviceSettings,
                Priority = -range, // Shortest distance on top
                Disabled = range == ent.Comp.Range,
                Act = () =>
                {
                    ent.Comp.Range = range;
                    _audio.PlayPvs(ent.Comp.ClickSound, ent);
                },
            });
        }
    }

    /// <summary>
    /// Deconstruction is handled by EmptyOnMachineDeconstruct, destruction has to drop the storage separately.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnDestruction(Entity<CEDispenserComponent> ent, ref DestructionEventArgs args)
    {
        if (_container.TryGetContainer(ent, ent.Comp.ContainerId, out var container))
            _container.EmptyContainer(container, true, Transform(ent).Coordinates);
    }
}
