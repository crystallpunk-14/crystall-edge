using System.Numerics;
using Content.Shared._CE.Water;
using JetBrains.Annotations;

namespace Content.Server._CE.Water;

/// <summary>
/// Currents: wherever water flows from tile to tile, the tiles it passes through get a current, its speed being the
/// flow divided by the water's depth (shallow water and a burst dam run fast). Currents are smoothed between steps
/// and die away once the water comes to rest. CESharedWaterCurrentController carries bodies along with them.
/// </summary>
public sealed partial class CEWaterSystem
{
    /// <summary>
    /// Currents are smoothed towards this step's flow by this share each step, so they don't flicker.
    /// </summary>
    private const float CurrentSmoothing = 0.3f;

    /// <summary>
    /// Share of a current kept each step once the water no longer flows there.
    /// </summary>
    private const float CurrentDecay = 0.75f;

    /// <summary>
    /// Slower currents stop.
    /// </summary>
    private const float MinCurrent = 0.03f;

    /// <summary>
    /// Depth below which water is treated as this deep when working out a current, so a thin film doesn't race.
    /// </summary>
    private const float MinCurrentDepth = 0.15f;

    /// <summary>
    /// Water flowing sideways during the current step: mass moved, by direction, for each tile it passed through.
    /// </summary>
    private readonly Dictionary<(EntityUid Grid, Vector2i Tile), Vector2> _flux = new();

    private readonly List<Vector2i> _stillTiles = new();

    /// <summary>
    /// Current of a tile, in tiles per second.
    /// </summary>
    [PublicAPI]
    public bool TryGetCurrent(EntityUid grid, Vector2i tile, out Vector2 current)
    {
        current = Vector2.Zero;
        return _waterQuery.TryComp(grid, out var water) && TryGetCurrent(water, tile, out current);
    }

    private static bool TryGetCurrent(CEWaterGridComponent water, Vector2i tile, out Vector2 current)
    {
        return water.Rivers.TryGetValue(tile, out current) || water.Currents.TryGetValue(tile, out current);
    }

    /// <summary>
    /// Whether any water on the grid is flowing.
    /// </summary>
    [PublicAPI]
    public bool HasCurrents(EntityUid grid)
    {
        return _waterQuery.TryComp(grid, out var water) && (water.Currents.Count > 0 || water.Rivers.Count > 0);
    }

    /// <summary>
    /// Records water moving sideways between two neighbouring tiles of one grid. Both tiles share the current.
    /// </summary>
    private void AddFlux(EntityUid grid, Vector2i from, Vector2i to, float mass)
    {
        var flux = (Vector2) (to - from) * mass * 0.5f;
        var fromKey = (grid, from);
        var toKey = (grid, to);
        _flux[fromKey] = _flux.GetValueOrDefault(fromKey) + flux;
        _flux[toKey] = _flux.GetValueOrDefault(toKey) + flux;
    }

    /// <summary>
    /// Turns the step's flows into currents, and lets currents die away where the water stopped.
    /// </summary>
    private void UpdateCurrents()
    {
        var stepTime = MathF.Max(_stepInterval, 0.01f);

        foreach (var ((gridUid, tile), flux) in _flux)
        {
            // A river flows its own way whatever the water around it does.
            if (!_waterQuery.TryComp(gridUid, out var water) || water.Rivers.ContainsKey(tile))
                continue;

            var depth = MathF.Max(GetMass(water, tile), MinCurrentDepth);
            var flow = flux / (depth * stepTime);
            if (flow.Length() > CESharedWaterCurrentController.MaxCurrent)
                flow = Vector2.Normalize(flow) * CESharedWaterCurrentController.MaxCurrent;

            var old = water.Currents.GetValueOrDefault(tile);
            SetCurrent((gridUid, water), tile, Vector2.Lerp(old, flow, CurrentSmoothing));
        }

        var query = EntityQueryEnumerator<CEWaterGridComponent>();
        while (query.MoveNext(out var uid, out var water))
        {
            if (water.Currents.Count == 0)
                continue;

            _stillTiles.Clear();
            foreach (var tile in water.Currents.Keys)
            {
                if (!_flux.ContainsKey((uid, tile)))
                    _stillTiles.Add(tile);
            }

            foreach (var tile in _stillTiles)
            {
                SetCurrent((uid, water), tile, water.Currents[tile] * CurrentDecay);
            }
        }

        _flux.Clear();
    }

    private void SetCurrent(Entity<CEWaterGridComponent> ent, Vector2i tile, Vector2 current)
    {
        var old = ent.Comp.Currents.GetValueOrDefault(tile);

        if (current.Length() < MinCurrent || GetMass(ent.Comp, tile) <= 0)
            ent.Comp.Currents.Remove(tile);
        else
            ent.Comp.Currents[tile] = current;

        // Clients only hear about it when the change shows in the rounded value they get.
        var now = ent.Comp.Currents.GetValueOrDefault(tile);
        if (CEWaterChunk.QuantizeCurrent(old) != CEWaterChunk.QuantizeCurrent(now))
            ent.Comp.DirtyChunks.Add(CEWaterChunk.GetChunkIndices(tile));
    }
}
