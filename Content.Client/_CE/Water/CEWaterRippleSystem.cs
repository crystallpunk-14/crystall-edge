using System.Numerics;
using Content.Shared._CE.Water;
using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared.Movement.Components;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Client._CE.Water;

/// <summary>
/// Rings spreading over the water from whatever moves in it, with splashes and wading or swimming sounds.
/// Purely visual: watches positions and the water depths the client already has.
/// </summary>
public sealed partial class CEWaterRippleSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private CEClientWaterSystem _water = default!;
    [Dependency] private CEWaterSurfaceSystem _surfaces = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedMapSystem _map = default!;

    [Dependency] private EntityQuery<InputMoverComponent> _moverQuery = default!;
    [Dependency] private EntityQuery<MapGridComponent> _gridQuery = default!;

    /// <summary>
    /// Most rings drawn at once per grid; must match the arrays in water_surface.swsl.
    /// </summary>
    public const int MaxRipples = 16;

    /// <summary>
    /// Seconds a ring lives; must match rippleLife in water_surface.swsl.
    /// </summary>
    public const float RippleLife = 1.6f;

    /// <summary>
    /// Water at least this deep (of 7) is swum in rather than waded through.
    /// </summary>
    private const byte SwimDepth = 4;

    /// <summary>
    /// Smaller moves between checks don't count as moving.
    /// </summary>
    private const float MoveThreshold = 0.03f;

    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(0.1);
    private static readonly TimeSpan WadeInterval = TimeSpan.FromSeconds(0.35);
    private static readonly TimeSpan StrokeInterval = TimeSpan.FromSeconds(0.6);

    private static readonly SoundSpecifier SplashSound = new SoundPathSpecifier("/Audio/Effects/Fluids/watersplash.ogg",
        AudioParams.Default.WithVolume(-4f).WithVariation(0.1f));

    private static readonly SoundSpecifier DropSound = new SoundPathSpecifier("/Audio/Effects/Fluids/splash.ogg",
        AudioParams.Default.WithVolume(-8f).WithVariation(0.15f));

    private static readonly SoundSpecifier WadeSound = new SoundCollectionSpecifier("FootstepWater",
        AudioParams.Default.WithVolume(-6f).WithVariation(0.1f));

    private static readonly SoundSpecifier StrokeSound = new SoundPathSpecifier("/Audio/Effects/Fluids/splash.ogg",
        AudioParams.Default.WithVolume(-14f).WithVariation(0.2f));

    private readonly Dictionary<EntityUid, List<Ripple>> _ripples = new();
    private readonly Dictionary<EntityUid, Tracked> _tracked = new();
    private readonly HashSet<EntityUid> _seen = new();
    private readonly List<EntityUid> _forget = new();
    private TimeSpan _nextCheck;

    private readonly record struct Ripple(Vector2 Position, TimeSpan Start, float Strength);

    private record struct Tracked(EntityUid Grid, Vector2 Position, byte Depth, TimeSpan NextRipple);

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var now = _timing.RealTime;
        PruneRipples(now);

        if (now < _nextCheck)
            return;

        _nextCheck = now + CheckInterval;
        _seen.Clear();

        var query = EntityQueryEnumerator<CEZPhysicsComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var zPhys, out var xform))
        {
            // Ghosts and anchored things don't disturb the water.
            if (!zPhys.VelocityGravity
                || xform.Anchored
                || xform.GridUid is not { } gridUid
                || xform.ParentUid != gridUid
                || !HasWaterOrSurface(gridUid)
                || !_gridQuery.TryComp(gridUid, out var grid))
                continue;

            _seen.Add(uid);
            Watch(uid, (gridUid, grid), xform, now);
        }

        _forget.Clear();
        foreach (var uid in _tracked.Keys)
        {
            if (!_seen.Contains(uid))
                _forget.Add(uid);
        }

        foreach (var uid in _forget)
        {
            _tracked.Remove(uid);
        }
    }

    private void Watch(EntityUid uid, Entity<MapGridComponent> grid, TransformComponent xform, TimeSpan now)
    {
        var position = xform.LocalPosition;
        var tile = _map.TileIndicesFor(grid, grid.Comp, xform.Coordinates);
        var depth = _water.GetDepth(grid, tile);

        // On the surface of full water below, it swims as in deep water.
        if (depth == 0 && _surfaces.TryGetSurface(grid, tile, out _))
            depth = CEWaterChunk.MaxDepth;

        if (!_tracked.TryGetValue(uid, out var tracked) || tracked.Grid != grid.Owner)
        {
            _tracked[uid] = new Tracked(grid, position, depth, now);
            return;
        }

        var isMob = _moverQuery.HasComp(uid);

        if (depth > 0 && tracked.Depth == 0)
        {
            // Into the water: a big splash.
            AddRipple(grid, position, 1f, now);
            _audio.PlayEntity(isMob ? SplashSound : DropSound, Filter.Local(), uid, false);
            tracked.NextRipple = now + WadeInterval;
        }
        else if (depth > 0 && now >= tracked.NextRipple && (position - tracked.Position).Length() > MoveThreshold)
        {
            var swimming = depth >= SwimDepth;
            AddRipple(grid, position, swimming ? 0.8f : 0.45f, now);
            tracked.NextRipple = now + (swimming ? StrokeInterval : WadeInterval);

            if (isMob)
                _audio.PlayEntity(swimming ? StrokeSound : WadeSound, Filter.Local(), uid, false);
        }

        tracked.Position = position;
        tracked.Depth = depth;
        _tracked[uid] = tracked;
    }

    private void AddRipple(EntityUid grid, Vector2 position, float strength, TimeSpan now)
    {
        if (!_ripples.TryGetValue(grid, out var list))
        {
            list = new List<Ripple>();
            _ripples[grid] = list;
        }

        list.Add(new Ripple(position, now, strength));
        if (list.Count > MaxRipples)
            list.RemoveAt(0);
    }

    private void PruneRipples(TimeSpan now)
    {
        foreach (var list in _ripples.Values)
        {
            list.RemoveAll(r => (now - r.Start).TotalSeconds >= RippleLife);
        }
    }

    /// <summary>
    /// Fills the arrays with the rings on a grid (grid-local positions, ages in seconds, strengths). Returns how many.
    /// </summary>
    public int GetRipples(EntityUid grid, Vector2[] positions, float[] ages, float[] strengths)
    {
        if (!_ripples.TryGetValue(grid, out var list))
            return 0;

        var now = _timing.RealTime;
        var count = Math.Min(list.Count, Math.Min(positions.Length, MaxRipples));
        for (var i = 0; i < count; i++)
        {
            var ripple = list[list.Count - 1 - i];
            positions[i] = ripple.Position;
            ages[i] = (float) (now - ripple.Start).TotalSeconds;
            strengths[i] = ripple.Strength;
        }

        return count;
    }

    /// <summary>
    /// The grid has water of its own or the surface of full water from the level below.
    /// </summary>
    private bool HasWaterOrSurface(EntityUid grid)
    {
        return _water.GetChunks(grid) is { Count: > 0 } || _surfaces.GetSurfaces(grid) is { Count: > 0 };
    }
}
