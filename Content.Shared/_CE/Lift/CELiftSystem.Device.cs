using Content.Shared.Destructible;
using Robust.Shared.Map.Components;

namespace Content.Shared._CE.Lift;

/// <summary>
/// The lift device (<see cref="CELiftDeviceComponent"/>): hangs its platform in the hole it faces and takes it away
/// when it goes.
/// </summary>
public sealed partial class CELiftSystem
{
    [SubscribeLocalEvent]
    private void OnDeviceMapInit(Entity<CELiftDeviceComponent> ent, ref MapInitEvent args)
    {
        if (_net.IsClient || ent.Comp.Platform != null)
            return;

        var xform = Transform(ent);
        if (xform.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return;

        var ahead = _map.TileIndicesFor(gridUid, grid, xform.Coordinates) + xform.LocalRotation.GetCardinalDir().ToIntVec();

        // Placing the core checks this too (TileAhead), but a lift spawned or mapped by hand skips the core.
        if (xform.MapUid is not { } map || HasFloor(map, _map.GridTileToWorldPos(gridUid, grid, ahead)))
            return;

        // Another lift already hangs its platform in this hole, say from across it, or a second one set up on the
        // same spot from the spawn menu.
        _platformsAhead.Clear();
        _lookup.GetLocalEntitiesIntersecting(gridUid, ahead, _platformsAhead, gridComp: grid);
        foreach (var other in _platformsAhead)
        {
            if (_platformQuery.HasComp(other))
                return;
        }

        var platform = Spawn(ent.Comp.PlatformPrototype, _map.GridTileToLocal(gridUid, grid, ahead));
        if (!_platformQuery.TryComp(platform, out var platformComp))
        {
            Log.Error($"{ToPrettyString(ent)} spawned {ToPrettyString(platform)} as its lift platform, which has no {nameof(CELiftPlatformComponent)}");
            return;
        }

        platformComp.Device = ent.Owner;
        Dirty(platform, platformComp);
        ent.Comp.Platform = platform;
        Dirty(ent);
    }

    /// <summary>
    /// Broken, the device lets go of its platform: it falls down the shaft with whoever rides it.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnDeviceDestroyed(Entity<CELiftDeviceComponent> ent, ref DestructionEventArgs args)
    {
        if (ent.Comp.Platform is not { } platform)
            return;

        ent.Comp.Platform = null;
        Dirty(ent);

        if (_platformQuery.TryComp(platform, out var platformComp))
        {
            platformComp.Device = null;
            Dirty(platform, platformComp);
        }

        _flight.DeactivateFlight(platform);
        _zLevels.WakeBody(platform);
    }

    [SubscribeLocalEvent]
    private void OnDeviceShutdown(Entity<CELiftDeviceComponent> ent, ref ComponentShutdown args)
    {
        // Clients only lose sight of the device; the server decides what happens to the platform.
        if (_net.IsClient || ent.Comp.Platform is not { } platform)
            return;

        QueueDel(platform);
    }

    /// <summary>
    /// Why the device can't be taken apart now: its platform is away from the device's level or riding.
    /// </summary>
    /// <returns>Null if it can, otherwise the locale id of the reason.</returns>
    public string? CanDismantle(Entity<CELiftDeviceComponent?> device)
    {
        if (!Resolve(device, ref device.Comp, false) ||
            device.Comp.Platform is not { } platform ||
            !_platformQuery.TryComp(platform, out var platformComp))
        {
            return null;
        }

        SettleIfBlocked((platform, platformComp));

        if (GetTarget(platform) != platformComp.Home || IsMoving((platform, platformComp)))
            return "ce-lift-platform-away";

        return null;
    }
}
