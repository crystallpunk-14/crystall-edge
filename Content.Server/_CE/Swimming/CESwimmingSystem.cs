using Content.Server._CE.Water;
using Content.Shared._CE.Swimming;
using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared.Actions;
using Content.Shared.Movement.Components;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;

namespace Content.Server._CE.Swimming;

/// <summary>
/// Decides who swims. A mob swims in water at least <see cref="SwimMass"/> deep, and on the surface of water that
/// fills the level below to the brim (a tile with no floor over full water), and gets out once the water is
/// <see cref="LeaveMass"/> or shallower. Swim up / dive move the swimmer along the water between z-levels,
/// including up to the surface of a full tile, from where it can climb out onto the shore of the level above.
/// </summary>
public sealed partial class CESwimmingSystem : CESharedSwimmingSystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private CEWaterSystem _water = default!;
    [Dependency] private SharedActionsSystem _actions = default!;

    [Dependency] private EntityQuery<CESwimmerComponent> _swimmerQuery = default!;

    /// <summary>
    /// Water this deep (4 of 7, as in Dwarf Fortress) makes a mob swim.
    /// </summary>
    public const float SwimMass = 4f / 7f;

    /// <summary>
    /// A swimmer gets out of the water once it is this shallow. Lower than <see cref="SwimMass"/>, so a swimmer
    /// at the edge of a pool doesn't flicker between swimming and walking.
    /// </summary>
    public const float LeaveMass = 2.5f / 7f;

    /// <summary>
    /// Water this full has a surface on the level above, if nothing covers it there.
    /// </summary>
    public const float SurfaceMass = 0.95f;

    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(0.2);
    private TimeSpan _nextCheck;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextCheck)
            return;

        _nextCheck = _timing.CurTime + CheckInterval;

        var query = EntityQueryEnumerator<InputMoverComponent, CEZPhysicsComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var zPhys, out var xform))
        {
            CheckSwimming(uid, zPhys, xform);
        }
    }

    private void CheckSwimming(EntityUid uid, CEZPhysicsComponent zPhys, TransformComponent xform)
    {
        var swimming = _swimmerQuery.HasComp(uid);

        // Ghosts and other bodies z-gravity doesn't pull don't swim either.
        if (!zPhys.VelocityGravity || !_water.TryGetTile(uid, out var grid, out var tile, xform))
        {
            if (swimming)
                RemComp<CESwimmerComponent>(uid);

            return;
        }

        var inWater = IsOnSurface(grid, tile) || _water.GetMass(grid, tile) >= (swimming ? LeaveMass : SwimMass);

        if (!swimming && inWater)
            StartSwimming(uid, zPhys);
        else if (swimming && !inWater)
            RemComp<CESwimmerComponent>(uid);
    }

    /// <summary>
    /// On top of water that fills the level below to the brim, with no floor in between.
    /// </summary>
    private bool IsOnSurface(Entity<MapGridComponent> grid, Vector2i tile)
    {
        return !_water.HasFloor(grid, tile)
               && _water.TryGetZGrid(grid, -1, out var below)
               && _water.GetMass(below, tile) >= SurfaceMass;
    }

    private void StartSwimming(EntityUid uid, CEZPhysicsComponent zPhys)
    {
        var swimmer = EnsureComp<CESwimmerComponent>(uid);
        swimmer.TargetMapHeight = zPhys.CurrentZLevel;

        _actions.AddAction(uid, ref swimmer.UpActionEntity, swimmer.UpActionProto);
        _actions.AddAction(uid, ref swimmer.DownActionEntity, swimmer.DownActionProto);
        Dirty(uid, swimmer);
    }

    [SubscribeLocalEvent]
    private void OnSwimmerRemove(Entity<CESwimmerComponent> ent, ref ComponentRemove args)
    {
        RemoveAction(ent.Comp.UpActionEntity);
        RemoveAction(ent.Comp.DownActionEntity);
    }

    [SubscribeLocalEvent]
    private void OnSwimUp(Entity<CESwimmerComponent> ent, ref CESwimActionUp args)
    {
        if (args.Handled || IsFlying(ent) || !TryGetLevelUp(ent, out var level))
            return;

        SetTargetHeight(ent, level);
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnSwimDown(Entity<CESwimmerComponent> ent, ref CESwimActionDown args)
    {
        if (args.Handled || IsFlying(ent) || !TryGetLevelDown(ent, out var level))
            return;

        SetTargetHeight(ent, level);
        args.Handled = true;
    }

    /// <summary>
    /// Up is open if the level above has no floor here and either goes on with deep water or is the surface of
    /// this tile's full water.
    /// </summary>
    private bool TryGetLevelUp(EntityUid uid, out int level)
    {
        level = 0;

        if (!_water.TryGetTile(uid, out var grid, out var tile)
            || !_water.TryGetZGrid(grid, 1, out var above)
            || _water.HasFloor(above, tile)
            || _water.IsBlocked(above, tile))
            return false;

        if (_water.GetMass(above, tile) < SwimMass && _water.GetMass(grid, tile) < SurfaceMass)
            return false;

        return TryGetLevel(above, out level);
    }

    /// <summary>
    /// Down is open if this level has no floor here and the level below has deep water.
    /// </summary>
    private bool TryGetLevelDown(EntityUid uid, out int level)
    {
        level = 0;

        if (!_water.TryGetTile(uid, out var grid, out var tile)
            || _water.HasFloor(grid, tile)
            || !_water.TryGetZGrid(grid, -1, out var below)
            || _water.GetMass(below, tile) < SwimMass)
            return false;

        return TryGetLevel(below, out level);
    }

    private bool TryGetLevel(EntityUid map, out int level)
    {
        level = 0;
        if (!TryComp<CEZMapComponent>(map, out var zMap))
            return false;

        level = zMap.Depth;
        return true;
    }

    private void RemoveAction(EntityUid? action)
    {
        if (action == null)
            return;

        _actions.RemoveAction(action.Value);
        QueueDel(action.Value);
    }
}
