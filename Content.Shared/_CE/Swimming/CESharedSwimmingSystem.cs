using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared._CE.ZLevels.Core.EntitySystems;
using Content.Shared._CE.ZLevels.Flight.Components;
using Content.Shared.Actions;
using Content.Shared.Gravity;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Systems;
using Content.Shared.CCVar;
using JetBrains.Annotations;
using Robust.Shared.Configuration;

namespace Content.Shared._CE.Swimming;

/// <summary>
/// Swimming physics, predicted on both sides. The server decides who swims (by water depth) and handles the
/// swim up / dive actions; here a <see cref="CESwimmerComponent"/> makes its owner weightless, turns off z-gravity,
/// makes it move slowly against the water's resistance, and holds its height the same way flight does
/// (see CESharedZFlightSystem).
/// </summary>
public abstract partial class CESharedSwimmingSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] protected CESharedZLevelsSystem ZLevels = default!;
    [Dependency] private MovementSpeedModifierSystem _movementSpeed = default!;
    [Dependency] private SharedGravitySystem _gravity = default!;

    [Dependency] private EntityQuery<CEZFlyerComponent> _flyerQuery = default!;
    [Dependency] private EntityQuery<CEZPhysicsComponent> _zPhysicsQuery = default!;
    [Dependency] private EntityQuery<GravityAffectedComponent> _gravityAffectedQuery = default!;

    private float _airFriction;

    public override void Initialize()
    {
        base.Initialize();

        _config.OnValueChanged(CCVars.AirFriction, v => _airFriction = v, true);
    }

    [SubscribeLocalEvent]
    private void OnSwimmerStartup(Entity<CESwimmerComponent> ent, ref ComponentStartup args)
    {
        RefreshSwimState(ent);
    }

    [SubscribeLocalEvent]
    private void OnSwimmerShutdown(Entity<CESwimmerComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent))
            return;

        // Whatever vertical speed the swim controller left behind would otherwise linger
        // for bodies nothing else slows down.
        if (_zPhysicsQuery.TryComp(ent, out var zPhys) && !zPhys.VelocityGravity)
            ZLevels.SetZVelocity((ent, zPhys), 0f);

        RefreshSwimState(ent);
    }

    [SubscribeLocalEvent]
    private void OnMapMove(Entity<CESwimmerComponent> ent, ref CEZLevelMapMoveEvent args)
    {
        ent.Comp.TargetMapHeight = args.CurrentZLevel;
        Dirty(ent);
    }

    [SubscribeLocalEvent]
    private void OnIsWeightless(Entity<CESwimmerComponent> ent, ref IsWeightlessEvent args)
    {
        if (args.Handled || !IsActive(ent))
            return;

        args.IsWeightless = true;
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnCanWeightlessMove(Entity<CESwimmerComponent> ent, ref CanWeightlessMoveEvent args)
    {
        if (IsActive(ent))
            args.CanMove = true;
    }

    [SubscribeLocalEvent]
    private void OnRefreshWeightlessModifiers(Entity<CESwimmerComponent> ent, ref RefreshWeightlessModifiersEvent args)
    {
        if (!IsActive(ent))
            return;

        // Water decides how the swimmer moves, whatever the mob's own weightless movement (flight) is like.
        // Friction ends up multiplied by the air friction cvar, so it is divided by it here.
        var airFriction = MathF.Max(_airFriction, 0.001f);
        args.WeightlessAcceleration = ent.Comp.Acceleration;
        args.WeightlessModifier = ent.Comp.SpeedModifier;
        args.WeightlessFriction = ent.Comp.Friction / airFriction;
        args.WeightlessFrictionNoInput = ent.Comp.FrictionNoInput / airFriction;
    }

    [SubscribeLocalEvent]
    private void OnCheckGravity(Entity<CESwimmerComponent> ent, ref CECheckGravityEvent args)
    {
        if (IsActive(ent))
            args.Gravity = 0f;
    }

    [SubscribeLocalEvent]
    private void OnChasmAttempt(Entity<CESwimmerComponent> ent, ref CEZLevelChasmAttempt args)
    {
        if (!args.Cancelled && IsActive(ent))
            args.Cancel();
    }

    [SubscribeLocalEvent]
    private void OnRefreshVelocityRaise(Entity<CESwimmerComponent> ent, ref CERefreshVelocityRaiseEvent args)
    {
        if (IsActive(ent))
            args.Raise = true;
    }

    [SubscribeLocalEvent]
    private void OnGetZVelocity(Entity<CESwimmerComponent> ent, ref CEGetZVelocityEvent args)
    {
        if (!IsActive(ent) || IsFlying(ent))
            return;

        var zPhys = args.Target.Comp;
        var speed = ent.Comp.SwimSpeed;
        var currentPos = zPhys.CurrentZLevel + zPhys.LocalPosition;
        var targetPos = ent.Comp.TargetMapHeight + 0.2f;
        var currentVelocity = zPhys.Velocity;

        var targetVelocity = Math.Clamp((targetPos - currentPos) * speed, -speed, speed);
        var velocityDelta = targetVelocity - currentVelocity;

        var upperBound = ent.Comp.TargetMapHeight + 0.9f;
        var lowerBound = ent.Comp.TargetMapHeight + 0.1f;
        var nextPos = currentPos + currentVelocity + velocityDelta;

        if (nextPos > upperBound)
            velocityDelta = upperBound - currentPos - currentVelocity;
        else if (nextPos < lowerBound)
            velocityDelta = lowerBound - currentPos - currentVelocity;

        args.VelocityDelta = velocityDelta;
    }

    /// <summary>
    /// True while the entity swims.
    /// </summary>
    [PublicAPI]
    public bool IsSwimming(Entity<CESwimmerComponent?> ent)
    {
        return Resolve(ent, ref ent.Comp, false) && IsActive((ent, ent.Comp));
    }

    protected bool IsFlying(EntityUid uid)
    {
        return _flyerQuery.TryComp(uid, out var flyer) && flyer.Active;
    }

    protected void SetTargetHeight(Entity<CESwimmerComponent> ent, int depth)
    {
        ent.Comp.TargetMapHeight = depth;
        Dirty(ent);
        ZLevels.WakeBody(ent.Owner);
    }

    /// <summary>
    /// Shutdown refreshes the state while the component still exists, so it must already count as not swimming.
    /// </summary>
    private static bool IsActive(Entity<CESwimmerComponent> ent)
    {
        return ent.Comp.LifeStage <= ComponentLifeStage.Running;
    }

    private void RefreshSwimState(EntityUid uid)
    {
        // Only parts the entity has: a swimmer component on something without z-physics or gravity
        // has nothing to refresh there.
        if (_zPhysicsQuery.HasComp(uid))
        {
            ZLevels.RefreshVelocityRaiseEvent(uid);
            ZLevels.UpdateGravityState(uid);
            ZLevels.WakeBody(uid);
        }

        if (_gravityAffectedQuery.HasComp(uid))
            _gravity.RefreshWeightless(uid);

        _movementSpeed.RefreshWeightlessModifiers(uid);
    }
}

/// <summary>
/// Instant action: swim one z-level up the water column.
/// </summary>
public sealed partial class CESwimActionUp : InstantActionEvent;

/// <summary>
/// Instant action: dive one z-level down the water column.
/// </summary>
public sealed partial class CESwimActionDown : InstantActionEvent;
