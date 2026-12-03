using Content.Shared._CE.Water;
using JetBrains.Annotations;

namespace Content.Server._CE.Water;

/// <summary>
/// Waterfalls: wherever water drops through a hole into a tile with room for it, that tile on the lower level gets a
/// fall rate (mass per second). Rates are smoothed between steps and die away once the water stops falling.
/// Clients draw a column of falling water with a splash at its foot from them.
/// </summary>
public sealed partial class CEWaterSystem
{
    /// <summary>
    /// Fall rates are smoothed towards this step's fall by this share each step, so they don't flicker.
    /// </summary>
    private const float FallSmoothing = 0.35f;

    /// <summary>
    /// Share of a fall rate kept each step once no more water falls there.
    /// </summary>
    private const float FallDecay = 0.7f;

    /// <summary>
    /// Thinner falls stop, in mass per second.
    /// </summary>
    private const float MinFall = 0.1f;

    /// <summary>
    /// Water that fell during the current step, by the tile it fell into.
    /// </summary>
    private readonly Dictionary<(EntityUid Grid, Vector2i Tile), float> _fallFlux = new();

    private readonly List<Vector2i> _stoppedFalls = new();

    /// <summary>
    /// How much water falls into the tile from the level above, in mass per second (1 fills a tile).
    /// </summary>
    [PublicAPI]
    public bool TryGetFall(EntityUid grid, Vector2i tile, out float rate)
    {
        rate = 0f;
        return _waterQuery.TryComp(grid, out var water) && water.Falls.TryGetValue(tile, out rate);
    }

    private void AddFall(EntityUid grid, Vector2i tile, float mass)
    {
        var key = (grid, tile);
        _fallFlux[key] = _fallFlux.GetValueOrDefault(key) + mass;
    }

    /// <summary>
    /// Turns the water that fell this step into fall rates, and lets falls die away where the water stopped.
    /// </summary>
    private void UpdateFalls()
    {
        var stepTime = MathF.Max(_stepInterval, 0.01f);

        foreach (var ((gridUid, tile), mass) in _fallFlux)
        {
            // Falling water may land on a grid that holds none of it: one falling on through into a river below.
            if (TerminatingOrDeleted(gridUid))
                continue;

            var water = EnsureComp<CEWaterGridComponent>(gridUid);
            var old = water.Falls.GetValueOrDefault(tile);
            SetFall((gridUid, water), tile, old + (mass / stepTime - old) * FallSmoothing);
        }

        var query = EntityQueryEnumerator<CEWaterGridComponent>();
        while (query.MoveNext(out var uid, out var water))
        {
            if (water.Falls.Count == 0)
                continue;

            _stoppedFalls.Clear();
            foreach (var tile in water.Falls.Keys)
            {
                if (!_fallFlux.ContainsKey((uid, tile)))
                    _stoppedFalls.Add(tile);
            }

            foreach (var tile in _stoppedFalls)
            {
                SetFall((uid, water), tile, water.Falls[tile] * FallDecay);
            }
        }

        _fallFlux.Clear();
    }

    private void SetFall(Entity<CEWaterGridComponent> ent, Vector2i tile, float rate)
    {
        var old = ent.Comp.Falls.GetValueOrDefault(tile);

        if (rate < MinFall)
            ent.Comp.Falls.Remove(tile);
        else
            ent.Comp.Falls[tile] = rate;

        // Clients only hear about it when the change shows in the rounded value they get.
        var now = ent.Comp.Falls.GetValueOrDefault(tile);
        if (CEWaterChunk.QuantizeFall(old) != CEWaterChunk.QuantizeFall(now))
            ent.Comp.DirtyChunks.Add(CEWaterChunk.GetChunkIndices(tile));
    }
}
