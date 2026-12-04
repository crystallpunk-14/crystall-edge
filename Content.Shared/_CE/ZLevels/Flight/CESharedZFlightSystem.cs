/*
 * This file is sublicensed under MIT License
 * https://github.com/space-wizards/space-station-14/blob/master/LICENSE.TXT
 */

using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared._CE.ZLevels.Core.EntitySystems;
using Content.Shared._CE.ZLevels.Flight.Components;
using Content.Shared.Actions;
using Content.Shared.Audio;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.Gravity;
using Content.Shared.Mobs;
using Content.Shared.Stunnable;
using JetBrains.Annotations;
using Robust.Shared.Analyzers;
using Robust.Shared.Serialization;

namespace Content.Shared._CE.ZLevels.Flight;

public abstract partial class CESharedZFlightSystem : EntitySystem
{
    [Dependency] private CESharedZLevelsSystem _zLevel = default!;
    [Dependency] private SharedAmbientSoundSystem _ambient = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedGravitySystem _gravity = default!;

    protected EntityQuery<CEZPhysicsComponent> ZPhyzQuery;

    public override void Initialize()
    {
        base.Initialize();

        ZPhyzQuery = GetEntityQuery<CEZPhysicsComponent>();
    }

    [SubscribeLocalEvent]
    private void OnFlightChasmAttempt(Entity<CEZFlyerComponent> ent, ref CEZLevelChasmAttempt args)
    {
        if (!ent.Comp.Active || args.Cancelled)
            return;

        args.Cancel();

        if (!ZPhyzQuery.TryComp(ent.Owner, out var zPhys))
            return;

        _zLevel.SetZPosition((ent.Owner, zPhys), 0f);

        if (zPhys.Velocity < 0)
            _zLevel.SetZVelocity((ent.Owner, zPhys), 0f);
    }

    [SubscribeLocalEvent]
    private void CheckWeightless(Entity<CEZFlyerComponent> ent, ref IsWeightlessEvent args)
    {
        if (!ent.Comp.Active || args.Handled)
            return;

        args.IsWeightless = true;
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnDamageDealt(Entity<CEZFlyerComponent> ent, ref DamageDealtEvent args)
    {
        if (!args.InterruptsDoAfters)
            return;

        var damageIncreased = false;
        foreach (var amount in args.Damage.DamageDict.Values)
        {
            if (amount <= 0)
                continue;

            damageIncreased = true;
            break;
        }

        if (!damageIncreased)
            return;

        DeactivateFlight((ent, ent));
    }

    [SubscribeLocalEvent]
    private void OnMobStateChanged(Entity<CEZFlyerComponent> ent, ref MobStateChangedEvent args)
    {
        DeactivateFlight((ent, ent));
    }

    [SubscribeLocalEvent]
    private void OnKnockDowned(Entity<CEZFlyerComponent> ent, ref KnockedDownEvent args)
    {
        DeactivateFlight((ent, ent));
    }

    [SubscribeLocalEvent]
    private void OnStunned(Entity<CEZFlyerComponent> ent, ref StunnedEvent args)
    {
        DeactivateFlight((ent, ent));
    }

    [SubscribeLocalEvent]
    private void OnStartFlight(Entity<CEZPhysicsComponent> ent, ref CEFlightStartedEvent args)
    {
        SetTargetHeight(ent.Owner, ent.Comp.CurrentZLevel);
        StartFlightVisuals(ent.Owner);
    }

    [SubscribeLocalEvent]
    private void OnStopFlight(Entity<CEZPhysicsComponent> ent, ref CEFlightStoppedEvent args)
    {
        StopFlightVisuals(ent.Owner);
    }

    [SubscribeLocalEvent]
    private void OnGetZVelocity(Entity<CEZFlyerComponent> ent, ref CEGetZVelocityEvent args)
    {
        if (!ent.Comp.Active)
            return;

        var zPhys = args.Target.Comp;
        var currentPos = zPhys.CurrentZLevel + zPhys.LocalPosition;
        var targetPos = ent.Comp.TargetMapHeight + ent.Comp.HoverHeight;
        var currentVelocity = zPhys.Velocity;

        var distanceToTarget = targetPos - currentPos;
        UpdateTraveling(ent, MathF.Abs(distanceToTarget) > ent.Comp.ArrivalTolerance);

        var braking = ent.Comp.Braking ?? ent.Comp.FlightSpeed;
        var targetVelocity = Math.Clamp(distanceToTarget * braking, -ent.Comp.FlightSpeed, ent.Comp.FlightSpeed);

        if (ent.Comp.Rigid)
        {
            args.VelocityDelta = (targetVelocity - currentVelocity) / args.FrameTime;
            return;
        }

        var velocityDelta = targetVelocity - currentVelocity;

        var upperBound = ent.Comp.TargetMapHeight + ent.Comp.MaxHeight;
        var lowerBound = ent.Comp.TargetMapHeight + ent.Comp.MinHeight;

        var newVelocity = currentVelocity + velocityDelta;
        var nextPos = currentPos + newVelocity;

        if (nextPos > upperBound)
        {
            var maxAllowedVelocity = upperBound - currentPos;
            velocityDelta = maxAllowedVelocity - currentVelocity;
        }
        else if (nextPos < lowerBound)
        {
            var maxAllowedVelocity = lowerBound - currentPos;
            velocityDelta = maxAllowedVelocity - currentVelocity;
        }

        args.VelocityDelta = velocityDelta;
    }

    /// <summary>
    /// Tells when the flyer sets off for its hover height and when it gets there: checked as it flies, where the
    /// distance is known anyway.
    /// </summary>
    private void UpdateTraveling(Entity<CEZFlyerComponent> ent, bool traveling)
    {
        if (ent.Comp.Traveling == traveling)
            return;

        ent.Comp.Traveling = traveling;
        DirtyField(ent, ent.Comp, nameof(CEZFlyerComponent.Traveling));

        if (traveling)
            RaiseLocalEvent(ent, new CEFlightDepartedEvent());
        else
            RaiseLocalEvent(ent, new CEFlightArrivedEvent());
    }

    [SubscribeLocalEvent]
    private void OnRefreshVelocityRaise(Entity<CEZFlyerComponent> ent, ref CERefreshVelocityRaiseEvent args)
    {
        if (ent.Comp.Active)
            args.Raise = true;
    }

    [SubscribeLocalEvent]
    private void OnGetGravity(Entity<CEZFlyerComponent> ent, ref CECheckGravityEvent args)
    {
        if (ent.Comp.Active)
            args.Gravity *= 0;
    }

    [PublicAPI]
    public bool TryActivateFlight(Entity<CEZFlyerComponent?> ent, CEZPhysicsComponent? zPhys = null)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return false;

        if (!Resolve(ent, ref zPhys, false))
            return false;

        if (ent.Comp.Active)
            return false;

        var ev = new CEStartFlightAttemptEvent();
        RaiseLocalEvent(ent, ev);

        if (ev.Cancelled)
            return false;

        ent.Comp.Active = true;
        DirtyField(ent, ent.Comp, nameof(CEZFlyerComponent.Active));

        _zLevel.RefreshVelocityRaiseEvent((ent, zPhys));
        _zLevel.UpdateGravityState((ent, zPhys));
        _zLevel.WakeBody((ent, zPhys));
        // Machines that fly, like lift platforms, have no weight to lose.
        if (TryComp<GravityAffectedComponent>(ent, out var gravityAffected))
            _gravity.RefreshWeightless((ent.Owner, gravityAffected));

        RaiseLocalEvent(ent, new CEFlightStartedEvent());
        return true;
    }

    [PublicAPI]
    public void DeactivateFlight(Entity<CEZFlyerComponent?> ent, CEZPhysicsComponent? zPhys = null)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return;

        if (!Resolve(ent, ref zPhys, false))
            return;

        if (!ent.Comp.Active)
            return;

        ent.Comp.Active = false;
        DirtyField(ent, ent.Comp, nameof(CEZFlyerComponent.Active));

        _zLevel.RefreshVelocityRaiseEvent((ent, zPhys));
        _zLevel.UpdateGravityState((ent, zPhys));
        // Machines that fly, like lift platforms, have no weight to lose.
        if (TryComp<GravityAffectedComponent>(ent, out var gravityAffected))
            _gravity.RefreshWeightless((ent.Owner, gravityAffected));

        RaiseLocalEvent(ent, new CEFlightStoppedEvent());
    }

    [PublicAPI]
    public void SetTargetHeight(Entity<CEZFlyerComponent?> ent, int targetHeight)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return;

        ent.Comp.TargetMapHeight = targetHeight;
        DirtyField(ent, ent.Comp, nameof(CEZFlyerComponent.TargetMapHeight));
    }

    private void StartFlightVisuals(Entity<CEZFlyerComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return;

        _appearance.SetData(ent, CEFlightVisuals.Active, true);
        _ambient.SetAmbience(ent, true);
    }

    private void StopFlightVisuals(Entity<CEZFlyerComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return;

        _appearance.SetData(ent, CEFlightVisuals.Active, false);
        _ambient.SetAmbience(ent, false);
    }
}

/// <summary>
/// Called on an entity when it attempts to start flight mode. Subscribe and cancel this event if you want to cancel your flight for any reason.
/// </summary>
public sealed partial class CEStartFlightAttemptEvent : CancellableEntityEventArgs;

/// <summary>
/// Called on an entity when it enters flight mode
/// </summary>
public sealed partial class CEFlightStartedEvent : EntityEventArgs;

/// <summary>
/// Called on an entity when it exits flight mode
/// </summary>
public sealed partial class CEFlightStoppedEvent : EntityEventArgs;

/// <summary>
/// Called on a flyer when it sets off for its hover height over a new target level.
/// See <see cref="CEZFlyerComponent.Traveling"/>.
/// </summary>
public sealed partial class CEFlightDepartedEvent : EntityEventArgs;

/// <summary>
/// Called on a flyer when it gets to its hover height over its target level.
/// See <see cref="CEZFlyerComponent.Traveling"/>.
/// </summary>
public sealed partial class CEFlightArrivedEvent : EntityEventArgs;


/// <summary>
/// Instant Action, raising the target flight level by 1
/// </summary>
public sealed partial class CEZFlightActionUp : InstantActionEvent
{
}

/// <summary>
/// Instant Action, lowering the target flight level by 1
/// </summary>
public sealed partial class CEZFlightActionDown : InstantActionEvent
{
}


[Serializable, NetSerializable]
public enum CEFlightVisuals
{
    Active,
}

/// <summary>
/// DoAfter event for starting flight with a delay
/// </summary>
[Serializable, NetSerializable]
public sealed partial class CEStartFlightDoAfterEvent : SimpleDoAfterEvent
{
}
