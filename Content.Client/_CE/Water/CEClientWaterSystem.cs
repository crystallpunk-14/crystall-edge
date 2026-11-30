using System.Numerics;
using Content.Shared._CE.Water;
using Content.Shared.GameTicking;
using Robust.Client.Graphics;

namespace Content.Client._CE.Water;

/// <summary>
/// Keeps the water depths the server sends and draws them with <see cref="CEWaterOverlay"/>, waterfalls also with
/// <see cref="CEWaterfallOverlay"/>.
/// <see cref="CEUnderwaterOverlay"/> tints the screen while the local mob is under water.
/// The client doesn't simulate water.
/// </summary>
public sealed partial class CEClientWaterSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlay = default!;

    private readonly Dictionary<NetEntity, Dictionary<Vector2i, CEWaterChunk>> _grids = new();

    /// <summary>
    /// Grids whose water changed since <see cref="TakeChangedGrids"/> was last called.
    /// </summary>
    private readonly HashSet<NetEntity> _changed = new();

    private readonly List<EntityUid> _changedBuffer = new();

    /// <summary>
    /// Number of chunks with flowing water, by grid.
    /// </summary>
    private readonly Dictionary<NetEntity, int> _currentChunks = new();

    /// <summary>
    /// Number of chunks with water falling into them from the level above, by grid.
    /// </summary>
    private readonly Dictionary<NetEntity, int> _fallChunks = new();

    public override void Initialize()
    {
        base.Initialize();

        _overlay.AddOverlay(new CEWaterOverlay());
        _overlay.AddOverlay(new CEWaterfallOverlay());
        _overlay.AddOverlay(new CEUnderwaterOverlay());
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _overlay.RemoveOverlay<CEWaterOverlay>();
        _overlay.RemoveOverlay<CEWaterfallOverlay>();
        _overlay.RemoveOverlay<CEUnderwaterOverlay>();
    }

    [SubscribeNetworkEvent]
    private void OnChunksUpdate(CEWaterChunksUpdateEvent ev)
    {
        if (!_grids.TryGetValue(ev.Grid, out var chunks))
        {
            chunks = new Dictionary<Vector2i, CEWaterChunk>();
            _grids[ev.Grid] = chunks;
        }

        var depthChanged = false;
        var currentChunks = _currentChunks.GetValueOrDefault(ev.Grid);
        var fallChunks = _fallChunks.GetValueOrDefault(ev.Grid);

        foreach (var (indices, chunk) in ev.Chunks)
        {
            chunks.TryGetValue(indices, out var old);
            if (old?.Current != null)
                currentChunks--;

            if (chunk?.Current != null)
                currentChunks++;

            if (old?.Fall != null)
                fallChunks--;

            if (chunk?.Fall != null)
                fallChunks++;

            // A chunk whose currents or falls alone changed needn't redraw surfaces.
            depthChanged |= old == null || chunk == null
                || old.Bit0 != chunk.Bit0 || old.Bit1 != chunk.Bit1 || old.Bit2 != chunk.Bit2
                || old.River != chunk.River;

            if (chunk == null)
                chunks.Remove(indices);
            else
                chunks[indices] = chunk;
        }

        _currentChunks[ev.Grid] = currentChunks;
        _fallChunks[ev.Grid] = fallChunks;

        if (depthChanged)
            _changed.Add(ev.Grid);
    }

    [SubscribeNetworkEvent]
    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        _grids.Clear();
        _changed.Clear();
        _currentChunks.Clear();
        _fallChunks.Clear();
    }

    /// <summary>
    /// Grids whose water changed since the last call (or every grid with water, if <paramref name="all"/>),
    /// skipping those the client doesn't know yet.
    /// </summary>
    public List<EntityUid> TakeChangedGrids(bool all)
    {
        _changedBuffer.Clear();

        if (all)
            _changed.UnionWith(_grids.Keys);

        foreach (var netGrid in _changed)
        {
            if (TryGetEntity(netGrid, out var grid))
                _changedBuffer.Add(grid.Value);
        }

        _changed.Clear();
        return _changedBuffer;
    }

    public Dictionary<Vector2i, CEWaterChunk>? GetChunks(EntityUid grid)
    {
        return _grids.GetValueOrDefault(GetNetEntity(grid));
    }

    public bool HasCurrents(EntityUid grid)
    {
        return _currentChunks.GetValueOrDefault(GetNetEntity(grid)) > 0;
    }

    /// <summary>
    /// Whether water falls into any tile of the grid from the level above.
    /// </summary>
    public bool HasFalls(EntityUid grid)
    {
        return _fallChunks.GetValueOrDefault(GetNetEntity(grid)) > 0;
    }

    /// <summary>
    /// How hard water falls into the tile from the level above: 0 when it doesn't, up to
    /// <see cref="CEWaterChunk.FallLevels"/>.
    /// </summary>
    public byte GetFallLevel(EntityUid grid, Vector2i tile)
    {
        if (GetChunks(grid) is not { } chunks
            || !chunks.TryGetValue(CEWaterChunk.GetChunkIndices(tile), out var chunk)
            || chunk.Fall == null)
            return 0;

        return chunk.Fall[CEWaterChunk.GetIndex(tile)];
    }

    /// <summary>
    /// Current of a tile in tiles per second, and its water mass guessed from its visible depth.
    /// </summary>
    public bool TryGetCurrent(EntityUid grid, Vector2i tile, out Vector2 current, out float mass)
    {
        current = Vector2.Zero;
        mass = 0f;

        if (GetChunks(grid) is not { } chunks
            || !chunks.TryGetValue(CEWaterChunk.GetChunkIndices(tile), out var chunk)
            || chunk.Current == null)
            return false;

        var index = CEWaterChunk.GetIndex(tile);
        current = chunk.GetCurrent(index);
        mass = chunk.Get(index) / (float) CEWaterChunk.MaxDepth;
        return current != Vector2.Zero;
    }

    public byte GetDepth(EntityUid grid, Vector2i tile)
    {
        if (GetChunks(grid) is not { } chunks
            || !chunks.TryGetValue(CEWaterChunk.GetChunkIndices(tile), out var chunk))
            return 0;

        return chunk.Get(CEWaterChunk.GetIndex(tile));
    }
}
