using System.Numerics;
using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared._CE.ZLevels.Core.EntitySystems;
using Content.Shared._CE.ZLevels.Flight;
using Content.Shared._CE.ZLevels.Flight.Components;
using Content.Shared.Popups;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;

namespace Content.Shared._CE.Lift;

/// <summary>
/// Lift platforms (<see cref="CELiftPlatformComponent"/>). The platform is built from Z-level mechanics: it flies to
/// the level picked in its menu as a rigid <see cref="CEZFlyerComponent"/>, and it is moving ground
/// (<see cref="CEZLevelHighGroundComponent.Moving"/>), so whatever stands on it rides along by plain Z-physics. This
/// system only decides where the platform may go.
/// </summary>
public sealed partial class CELiftSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private CESharedZLevelsSystem _zLevels = default!;
    [Dependency] private CESharedZFlightSystem _flight = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    [Dependency] private EntityQuery<CEZMapComponent> _zMapQuery = default!;
    [Dependency] private EntityQuery<CEZPhysicsComponent> _zPhysicsQuery = default!;
    [Dependency] private EntityQuery<CEZFlyerComponent> _flyerQuery = default!;
    [Dependency] private EntityQuery<CELiftPlatformComponent> _platformQuery = default!;

    private readonly List<int> _stops = new();
    private readonly HashSet<EntityUid> _platformsAhead = new();

    [SubscribeLocalEvent]
    private void OnPlatformMapInit(Entity<CELiftPlatformComponent> ent, ref MapInitEvent args)
    {
        if (_zMapQuery.TryComp(Transform(ent).MapUid, out var zMap))
        {
            ent.Comp.Home = zMap.Depth;
            Dirty(ent);
        }

        _flight.TryActivateFlight(ent.Owner);
        _flight.SetTargetHeight(ent.Owner, ent.Comp.Home);
    }

    [SubscribeLocalEvent]
    private void OnPlatformDeparted(Entity<CELiftPlatformComponent> ent, ref CEFlightDepartedEvent args)
    {
        // Flight is simulated on clients too; the sounds are played by the server.
        if (_net.IsClient || ent.Comp.RideSound == null || ent.Comp.RideSoundStream != null)
            return;

        ent.Comp.RideSoundStream = _audio.PlayPvs(ent.Comp.RideSound, ent, ent.Comp.RideSound.Params.WithLoop(true))?.Entity;
    }

    [SubscribeLocalEvent]
    private void OnPlatformArrived(Entity<CELiftPlatformComponent> ent, ref CEFlightArrivedEvent args)
    {
        if (_net.IsClient)
            return;

        StopRideSound(ent);
        _audio.PlayPvs(ent.Comp.StopSound, ent);
    }

    /// <summary>
    /// The lift broke and the platform falls.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnPlatformFlightStopped(Entity<CELiftPlatformComponent> ent, ref CEFlightStoppedEvent args)
    {
        StopRideSound(ent);
    }

    private void StopRideSound(Entity<CELiftPlatformComponent> ent)
    {
        ent.Comp.RideSoundStream = _audio.Stop(ent.Comp.RideSoundStream);
    }

    [SubscribeLocalEvent]
    private void OnPlatformShutdown(Entity<CELiftPlatformComponent> ent, ref ComponentShutdown args)
    {
        StopRideSound(ent);

        if (TryComp<CELiftDeviceComponent>(ent.Comp.Device, out var device) && device.Platform == ent.Owner)
        {
            device.Platform = null;
            Dirty(ent.Comp.Device.Value, device);
        }
    }

    /// <summary>
    /// Sends the platform to the level (Z-level depth) <paramref name="level"/>, one of <see cref="GetStops"/>.
    /// A platform on its way can be sent elsewhere: it turns around or goes on to the new level.
    /// </summary>
    /// <returns>Null on success, otherwise the locale id of the reason it failed.</returns>
    public string? TryRideTo(Entity<CELiftPlatformComponent> ent, int level)
    {
        if (!_flyerQuery.TryComp(ent, out var flyer))
            return "ce-lift-unreachable";

        // Its lift broke and let it fall.
        if (!flyer.Active)
            return "ce-lift-broken";

        SettleIfBlocked(ent);
        if (level == flyer.TargetMapHeight)
            return IsMoving(ent) ? null : "ce-lift-already-here";

        GetStops(ent, _stops);
        if (!_stops.Contains(level))
            return "ce-lift-unreachable";

        _flight.SetTargetHeight((ent.Owner, flyer), level);

        // Asleep on a floor, the platform wouldn't feel its new target.
        _zLevels.WakeBody(ent.Owner);
        return null;
    }

    /// <summary>
    /// A platform whose way got blocked, by a floor laid in the shaft below it or a ceiling above, stops pressing
    /// against it: the level it is on becomes its target. Checked whenever someone deals with the platform, so a
    /// blocked platform costs nothing while nobody does.
    /// </summary>
    private void SettleIfBlocked(Entity<CELiftPlatformComponent> ent)
    {
        if (!_flyerQuery.TryComp(ent, out var flyer) || !flyer.Active || !_zPhysicsQuery.TryComp(ent, out var z))
            return;

        // On its way the target is always among the stops from where the platform is.
        GetStops(ent, _stops);
        if (_stops.Contains(flyer.TargetMapHeight))
            return;

        _flight.SetTargetHeight((ent.Owner, flyer), z.CurrentZLevel);
        _zLevels.WakeBody(ent.Owner);
    }

    /// <summary>
    /// The level (Z-level depth) the platform rides to or stands on.
    /// </summary>
    public int? GetTarget(EntityUid platform)
    {
        return _flyerQuery.TryComp(platform, out var flyer) ? flyer.TargetMapHeight : null;
    }

    public bool IsMoving(Entity<CELiftPlatformComponent> ent)
    {
        return _flyerQuery.TryComp(ent, out var flyer) &&
               _zPhysicsQuery.TryComp(ent, out var z) &&
               MathF.Abs(flyer.TargetMapHeight + flyer.HoverHeight - (z.CurrentZLevel + z.LocalPosition)) > flyer.ArrivalTolerance;
    }

    /// <summary>
    /// The levels (Z-level depths, lowest first) the platform can ride to from where it is: up while there is a hole
    /// above it, down while there is no floor under it, at most <see cref="CELiftPlatformComponent.MaxLevels"/> away
    /// from its home level.
    /// </summary>
    public void GetStops(Entity<CELiftPlatformComponent> ent, List<int> stops)
    {
        stops.Clear();
        var xform = Transform(ent);
        if (xform.MapUid is not { } mapUid || !_zMapQuery.TryComp(mapUid, out var zMap))
            return;

        var position = _transform.GetWorldPosition(xform);
        var top = ent.Comp.Home + ent.Comp.MaxLevels;
        var bottom = ent.Comp.Home - ent.Comp.MaxLevels;
        stops.Add(zMap.Depth);

        Entity<CEZMapComponent> map = (mapUid, zMap);
        while (map.Comp.Depth < top &&
               !_zLevels.HasTileAbove(position, (map.Owner, map.Comp)) &&
               _zLevels.TryMapUp((map.Owner, map.Comp), out var above))
        {
            map = above;
            stops.Add(map.Comp.Depth);
        }

        map = (mapUid, zMap);
        while (map.Comp.Depth > bottom &&
               !HasFloor(map, position) &&
               _zLevels.TryMapDown((map.Owner, map.Comp), out var below))
        {
            map = below;
            stops.Add(map.Comp.Depth);
        }

        stops.Sort();
    }

    private bool HasFloor(EntityUid map, Vector2 position)
    {
        return _map.TryFindGridAt(map, position, out var gridUid, out var grid) &&
               _map.TryGetTileRef(gridUid, grid, position, out var tileRef) &&
               !tileRef.Tile.IsEmpty;
    }
}
