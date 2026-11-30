using System.Diagnostics;
using JetBrains.Annotations;
using Robust.Shared.Map.Components;

namespace Content.Server._CE.Water;

/// <summary>
/// Cellular automaton for liquids with a tiny bit of compressibility: a tile under a full column holds slightly more
/// than a full tile, and that excess is what pushes water sideways and back up connected shafts. Every step reads the
/// masses as they were at the start of the step and applies all flows at the end, so the order tiles are processed in
/// doesn't matter.
/// </summary>
public sealed partial class CEWaterSystem
{
    /// <summary>
    /// A tile filled up to the full height of its z-level.
    /// </summary>
    public const float MaxMass = 1f;

    /// <summary>
    /// How much more a tile holds per full tile of water resting on it.
    /// </summary>
    private const float MaxCompress = 0.04f;

    /// <summary>
    /// Less water than this is no water.
    /// </summary>
    private const float MinMass = 0.0005f;

    /// <summary>
    /// Smaller flows are ignored, so water comes to rest instead of creeping forever.
    /// </summary>
    private const float MinFlow = 0.0002f;

    /// <summary>
    /// Water this thin stops spreading and stays as a puddle, the way surface tension holds real water together.
    /// About one visible depth level.
    /// </summary>
    private const float PuddleMass = 0.12f;

    /// <summary>
    /// Share of the level difference passed to each of the four sides per step.
    /// </summary>
    private const float SideShare = 0.2f;

    /// <summary>
    /// Most water moving up or down between z-levels per step.
    /// </summary>
    private const float MaxVerticalFlow = 1f;

    /// <summary>
    /// Steps without any flow after which a tile stops being processed.
    /// </summary>
    private const byte StepsToSleep = 4;

    private bool _enabled;
    private float _stepInterval;
    private float _maxProcessTime;
    private float _stepAccumulator;

    private readonly Queue<(EntityUid Grid, Vector2i Tile)> _stepQueue = new();
    private readonly List<(EntityUid Grid, Vector2i Tile)> _stepBuffer = new();
    private readonly Dictionary<(EntityUid Grid, Vector2i Tile), float> _deltas = new();
    private readonly List<Vector2i> _openSides = new();
    private readonly Stopwatch _stopwatch = new();

    private void UpdateSimulation(float frameTime)
    {
        if (!_enabled)
            return;

        _stepAccumulator += frameTime;

        if (_stepQueue.Count == 0)
        {
            if (_stepAccumulator < _stepInterval)
                return;

            _stepAccumulator = 0;
            FillStepQueue();
        }

        _stopwatch.Restart();
        while (_stepQueue.TryDequeue(out var item))
        {
            ProcessTile(item.Grid, item.Tile);

            if (_stopwatch.Elapsed.TotalMilliseconds >= _maxProcessTime)
                break;
        }

        if (_stepQueue.Count == 0)
            ApplyDeltas();
    }

    /// <summary>
    /// Runs one whole simulation step at once, ignoring the time budget.
    /// Finishes the current step first if one is underway.
    /// </summary>
    [PublicAPI]
    public void SimulateStep()
    {
        if (_stepQueue.Count == 0)
            FillStepQueue();

        while (_stepQueue.TryDequeue(out var item))
        {
            ProcessTile(item.Grid, item.Tile);
        }

        ApplyDeltas();
    }

    /// <summary>
    /// Number of tiles currently being simulated on all grids.
    /// </summary>
    [PublicAPI]
    public int GetActiveTileCount()
    {
        var count = 0;
        var query = EntityQueryEnumerator<CEWaterGridComponent>();
        while (query.MoveNext(out var water))
        {
            count += water.Active.Count;
        }

        return count;
    }

    private void FillStepQueue()
    {
        _stepBuffer.Clear();
        _deltas.Clear();

        var query = EntityQueryEnumerator<CEWaterGridComponent>();
        while (query.MoveNext(out var uid, out var water))
        {
            foreach (var tile in water.Active)
            {
                _stepBuffer.Add((uid, tile));
            }
        }

        // Flows are applied at the end of the step, so the order only matters for spreading the work over ticks.
        _random.Shuffle(_stepBuffer);

        foreach (var item in _stepBuffer)
        {
            _stepQueue.Enqueue(item);
        }

        _stepBuffer.Clear();
    }

    private void ApplyDeltas()
    {
        foreach (var ((gridUid, tile), delta) in _deltas)
        {
            var water = EnsureComp<CEWaterGridComponent>(gridUid);

            // A source keeps its level whatever flows in or out: it gives endless water and swallows any excess.
            var mass = water.Sources.TryGetValue(tile, out var sourceMass)
                ? sourceMass
                : GetMass(water, tile) + delta;

            SetMass((gridUid, water), tile, mass);
        }

        _deltas.Clear();
        UpdateCurrents();
        UpdateFalls();
    }

    private void ProcessTile(EntityUid gridUid, Vector2i tile)
    {
        if (!_waterQuery.TryComp(gridUid, out var water) || !_gridQuery.TryComp(gridUid, out var gridComp))
            return;

        Entity<MapGridComponent> grid = (gridUid, gridComp);

        var mass = GetMass(water, tile);
        if (mass <= 0)
        {
            Sleep(water, tile);
            return;
        }

        var blocked = IsBlocked(grid, tile);

        // A wall built over a source dries it up, or it would keep pouring water out of the wall.
        if (blocked)
            RemoveSource((gridUid, water), tile);

        var flowed = blocked
            ? PushOutOfWall(grid, tile, mass)
            : Flow(grid, water, tile, mass);

        if (flowed)
            return;

        var idle = (byte) (water.IdleSteps.GetValueOrDefault(tile) + 1);
        if (idle < StepsToSleep)
        {
            water.IdleSteps[tile] = idle;
            return;
        }

        Sleep(water, tile);
    }

    /// <summary>
    /// Down through a hole first, then levelling out with the sides, then what is left under pressure goes up.
    /// </summary>
    private bool Flow(Entity<MapGridComponent> grid, CEWaterGridComponent water, Vector2i tile, float mass)
    {
        var remaining = mass;
        var flowed = false;

        if (!HasFloor(grid, tile))
        {
            if (!TryGetZGrid(grid, -1, out var below))
            {
                // Nothing below: the water is gone.
                AddDelta(grid, tile, -remaining);
                return true;
            }

            // The top of a wall below holds water like a floor.
            if (!IsBlocked(below, tile))
            {
                var belowMass = GetMass(below, tile);

                // A source swallows whatever falls on it (a river carries it away), so water never piles up on top
                // of a full one and spills over its banks.
                if (IsSourceTile(below, tile))
                {
                    flowed |= Move(grid, below, tile, tile, ref remaining, remaining, MaxVerticalFlow, damp: false,
                        fall: belowMass < MaxMass);
                    return flowed;
                }

                // Falling into an open tile right over a source (a waterfall into a river), the water goes on into
                // the source at once: the open tile only shows the fall, it never holds any water.
                if (belowMass < MaxMass
                    && !HasFloor(below, tile)
                    && TryGetZGrid(below, -1, out var under)
                    && !IsBlocked(under, tile)
                    && IsSourceTile(under, tile))
                {
                    var through = MathF.Min(remaining, MaxVerticalFlow);
                    if (Move(grid, under, tile, tile, ref remaining, through, MaxVerticalFlow, damp: false))
                    {
                        AddFall(below, tile, through);
                        flowed = true;
                    }

                    return flowed;
                }

                var flow = StableBelow(remaining + belowMass) - belowMass;

                // Water with room to fall into just falls; only pressure flows into a full tile are damped.
                var freeFall = belowMass < MaxMass;
                flowed |= Move(grid, below, tile, tile, ref remaining, flow, MaxVerticalFlow, damp: !freeFall, fall: freeFall);

                // Falling water doesn't spread over the edge of the hole.
                if (freeFall)
                    return flowed;
            }
        }

        if (remaining <= 0)
            return flowed;

        // A shallow river runs in a bed worn into the ground, lower than the land on its banks: it pours out where the
        // ground falls away (over the edge of a hill, into a hole), but doesn't spill onto the dry ground beside it.
        var inBed = mass < MaxMass && water.Rivers.ContainsKey(tile);

        // Every side gets its share of the level difference as it was before this tile gave anything away.
        var level = remaining;
        if (level > PuddleMass)
        {
            foreach (var offset in Sides)
            {
                var side = tile + offset;
                if (IsBlocked(grid, side) || inBed && HasFloor(grid, side))
                    continue;

                var flow = (level - GetMass(water, side)) * SideShare;
                flowed |= Move(grid, grid, tile, side, ref remaining, flow, float.MaxValue, damp: false);

                if (remaining <= 0)
                    return flowed;
            }
        }

        if (TryGetZGrid(grid, 1, out var above) && !HasFloor(above, tile) && !IsBlocked(above, tile))
        {
            var aboveMass = GetMass(above, tile);
            var flow = remaining - StableBelow(remaining + aboveMass);
            flowed |= Move(grid, above, tile, tile, ref remaining, flow, MaxVerticalFlow, damp: true);
        }

        return flowed;
    }

    /// <summary>
    /// A wall or closed door built over water pushes it out to its open sides.
    /// </summary>
    private bool PushOutOfWall(Entity<MapGridComponent> grid, Vector2i tile, float mass)
    {
        _openSides.Clear();
        foreach (var offset in Sides)
        {
            if (!IsBlocked(grid, tile + offset))
                _openSides.Add(tile + offset);
        }

        AddDelta(grid, tile, -mass);
        foreach (var side in _openSides)
        {
            AddDelta(grid, side, mass / _openSides.Count);
        }

        return true;
    }

    private bool Move(
        EntityUid fromGrid,
        EntityUid toGrid,
        Vector2i from,
        Vector2i to,
        ref float remaining,
        float flow,
        float maxFlow,
        bool damp,
        bool fall = false)
    {
        // Pressure flows are halved, which keeps stacked tiles from overshooting and sloshing back and forth.
        if (damp && flow > MinFlow)
            flow *= 0.5f;

        flow = Math.Clamp(flow, 0f, MathF.Min(maxFlow, remaining));
        if (flow <= MinFlow)
            return false;

        // Both ends keep their level anyway; letting water move between them would keep a whole sea awake forever.
        if (IsSourceTile(fromGrid, from) && IsSourceTile(toGrid, to))
            return false;

        AddDelta(fromGrid, from, -flow);
        AddDelta(toGrid, to, flow);
        remaining -= flow;

        // Water moving sideways on one level makes a current; falling and rising water doesn't.
        if (fromGrid == toGrid && from != to)
            AddFlux(fromGrid, from, to, flow);

        // Water dropping into a tile with room below makes a waterfall there.
        if (fall)
            AddFall(toGrid, to, flow);

        return true;
    }

    private bool IsSourceTile(EntityUid grid, Vector2i tile)
    {
        return _waterQuery.TryComp(grid, out var water) && water.Sources.ContainsKey(tile);
    }

    private void AddDelta(EntityUid grid, Vector2i tile, float delta)
    {
        var key = (grid, tile);
        _deltas[key] = _deltas.GetValueOrDefault(key) + delta;
    }

    /// <summary>
    /// How much of this total the lower of two stacked tiles holds when the water is at rest.
    /// </summary>
    private static float StableBelow(float total)
    {
        if (total <= MaxMass)
            return MaxMass;

        if (total < 2 * MaxMass + MaxCompress)
            return (MaxMass * MaxMass + total * MaxCompress) / (MaxMass + MaxCompress);

        return (total + MaxCompress) / 2;
    }
}
