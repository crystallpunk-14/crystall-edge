using System.Numerics;
using Content.Server._CE.GOAP.Steering;
using Content.Shared._CE.GOAP;
using Content.Shared._CE.GOAP.Components;
using Content.Shared._CE.Trade.Components;
using Content.Shared.Interaction;
using Content.Shared.Maps;
using Content.Shared.Physics;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Server._CE.GOAP.Actions;

/// <summary>
/// Takes the shop counter in the <see cref="CEGOAPAction.Target"/> slot and stands above it, facing the
/// customer. Runs until the planner switches to something else.
/// </summary>
public sealed partial class CEGOAPAttendCounterAction : CEGOAPActionBase<CEGOAPAttendCounterAction>;

/// <summary>
/// Per-agent state of a running <see cref="CEGOAPAttendCounterAction"/>.
/// </summary>
[RegisterComponent, Access(typeof(CEGOAPAttendCounterActionSystem))]
public sealed partial class CEGOAPAttendCounterComponent : Component
{
    [ViewVariables]
    public EntityUid Counter;

    /// <summary>
    /// Where the agent stands while attending.
    /// </summary>
    [ViewVariables]
    public EntityCoordinates Spot;
}

public sealed partial class CEGOAPAttendCounterActionSystem : CEGOAPActionSystem<CEGOAPAttendCounterAction>
{
    [Dependency] private CEGOAPSteeringSystem _steering = default!;
    [Dependency] private RotateToFaceSystem _rotateToFace = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private TurfSystem _turf = default!;

    [Dependency] private EntityQuery<CETradeCounterComponent> _counterQuery = default!;
    [Dependency] private EntityQuery<MapGridComponent> _gridQuery = default!;

    private const float ArriveRange = 0.15f;

    /// <summary>
    /// Tiles around the counter, the one right above it first, then farther and farther from it.
    /// </summary>
    private static readonly Vector2i[] Spots =
    [
        new(0, 1), new(-1, 1), new(1, 1), new(-1, 0), new(1, 0), new(-1, -1), new(1, -1), new(0, -1),
    ];

    protected override void OnActionStartup(
        Entity<CEGOAPComponent> ent,
        ref CEGOAPActionStartupEvent<CEGOAPAttendCounterAction> args)
    {
        if (Goap.ResolveTarget(ent, args.Action.Target).Entity is not { } counter
            || !_counterQuery.TryComp(counter, out var comp)
            || !TryFindSpot(counter, out var spot))
            return;

        // One counter per shadow.
        var query = EntityQueryEnumerator<CETradeCounterComponent>();
        while (query.MoveNext(out var other))
        {
            if (other.Attendant == ent.Owner)
                other.Attendant = null;
        }

        comp.Attendant = ent;

        var state = EnsureComp<CEGOAPAttendCounterComponent>(ent);
        state.Counter = counter;
        state.Spot = spot;
    }

    protected override void OnActionUpdate(
        Entity<CEGOAPComponent> ent,
        ref CEGOAPActionUpdateEvent<CEGOAPAttendCounterAction> args)
    {
        // Fails when the nearest busy counter is no longer the one taken, so the new one gets its own startup.
        if (!TryComp<CEGOAPAttendCounterComponent>(ent, out var state)
            || Goap.ResolveTarget(ent, args.Action.Target).Entity != state.Counter)
        {
            args.Status = CEGOAPActionStatus.Failed;
            return;
        }

        switch (_steering.Navigate(ent, state.Spot, ArriveRange))
        {
            case CEGOAPSteeringStatus.NoPath:
                args.Status = CEGOAPActionStatus.Failed;
                return;
            case CEGOAPSteeringStatus.InRange:
                _rotateToFace.TryFaceCoordinates(ent, _transform.GetWorldPosition(state.Counter));
                break;
        }

        args.Status = CEGOAPActionStatus.Running;
    }

    protected override void OnActionShutdown(
        Entity<CEGOAPComponent> ent,
        ref CEGOAPActionShutdownEvent<CEGOAPAttendCounterAction> args)
    {
        // The counter stays taken: a conversation may interrupt the shadow without giving its place away.
        RemComp<CEGOAPAttendCounterComponent>(ent);
        _steering.Stop(ent.Owner);
    }

    private bool TryFindSpot(EntityUid counter, out EntityCoordinates spot)
    {
        spot = default;
        var xform = Transform(counter);
        if (xform.GridUid is not { } gridUid || !_gridQuery.TryComp(gridUid, out var grid))
            return false;

        var origin = _map.TileIndicesFor(gridUid, grid, xform.Coordinates);
        foreach (var offset in Spots)
        {
            var indices = origin + offset;
            if (!_map.TryGetTileRef(gridUid, grid, indices, out var tile)
                || tile.Tile.IsEmpty
                || _turf.IsTileBlocked(tile, CollisionGroup.MobMask))
                continue;

            spot = _map.GridTileToLocal(gridUid, grid, indices);
            // Right above the counter the shadow leans in by half a tile.
            if (offset == Spots[0])
                spot = spot.Offset(new Vector2(0f, -0.5f));

            return true;
        }

        return false;
    }
}
