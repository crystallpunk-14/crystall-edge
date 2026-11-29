using Content.Shared._CE.Water;
using Content.Shared.GameTicking;
using Robust.Client.Graphics;

namespace Content.Client._CE.Water;

/// <summary>
/// Keeps the water depths the server sends and draws them with <see cref="CEWaterOverlay"/>.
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

    public override void Initialize()
    {
        base.Initialize();

        _overlay.AddOverlay(new CEWaterOverlay());
        _overlay.AddOverlay(new CEUnderwaterOverlay());
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _overlay.RemoveOverlay<CEWaterOverlay>();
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

        foreach (var (indices, chunk) in ev.Chunks)
        {
            if (chunk == null)
                chunks.Remove(indices);
            else
                chunks[indices] = chunk;
        }

        _changed.Add(ev.Grid);
    }

    [SubscribeNetworkEvent]
    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        _grids.Clear();
        _changed.Clear();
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

    public byte GetDepth(EntityUid grid, Vector2i tile)
    {
        if (GetChunks(grid) is not { } chunks
            || !chunks.TryGetValue(CEWaterChunk.GetChunkIndices(tile), out var chunk))
            return 0;

        return chunk.Get(CEWaterChunk.GetIndex(tile));
    }
}
