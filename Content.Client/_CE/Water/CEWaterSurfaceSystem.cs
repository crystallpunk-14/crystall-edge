using Content.Shared._CE.Water;
using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared._CE.ZLevels.Core.EntitySystems;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;

namespace Content.Client._CE.Water;

/// <summary>
/// Open tiles over water filled to the top (depth 7) on the level below show the water's surface on their own level,
/// unless they hold water of their own: the surface is drawn once, at the top of a column of water.
/// Surfaces are grouped into bodies of water: big ones read as sea, with foaming waves; small ones as calm lakes.
/// Rivers always look like a lake and are left out of the bodies, so a river running into the sea doesn't turn
/// into sea, and a long river doesn't either. Purely visual, worked out from the water depths the client already has.
/// </summary>
public sealed partial class CEWaterSurfaceSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private CEClientWaterSystem _water = default!;
    [Dependency] private CESharedZLevelsSystem _zLevels = default!;
    [Dependency] private SharedMapSystem _map = default!;

    [Dependency] private EntityQuery<CEZMapComponent> _zMapQuery = default!;
    [Dependency] private EntityQuery<MapGridComponent> _gridQuery = default!;

    /// <summary>
    /// A body of water with at least this many surface tiles is sea rather than a lake.
    /// </summary>
    public const int SeaTiles = 400;

    private static readonly TimeSpan RecheckInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Everything is rechecked this often anyway, for floors built or dug out on the surface's level.
    /// </summary>
    private static readonly TimeSpan FullRecheckInterval = TimeSpan.FromSeconds(10);

    private static readonly Vector2i[] Sides =
    [
        new(1, 0), new(-1, 0), new(0, 1), new(0, -1),
    ];

    /// <summary>
    /// Surfaces by the grid they lie on (the level above the water).
    /// </summary>
    private readonly Dictionary<EntityUid, Dictionary<Vector2i, CEWaterSurfaceChunk>> _surfaces = new();

    private TimeSpan _nextCheck;
    private TimeSpan _nextFullCheck;

    private readonly HashSet<Vector2i> _surfaceTiles = new();
    private readonly List<Vector2i> _riverTiles = new();
    private readonly HashSet<Vector2i> _visited = new();
    private readonly Queue<Vector2i> _frontier = new();
    private readonly List<Vector2i> _body = new();
    private readonly HashSet<EntityUid> _rebuild = new();

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var now = _timing.RealTime;
        if (now < _nextCheck)
            return;

        _nextCheck = now + RecheckInterval;

        var full = now >= _nextFullCheck;
        if (full)
            _nextFullCheck = now + FullRecheckInterval;

        _rebuild.Clear();
        foreach (var waterGrid in _water.TakeChangedGrids(full))
        {
            // Water appearing or leaving on a level also hides or shows the surface over the level below.
            _rebuild.Add(waterGrid);
            if (_zMapQuery.TryComp(waterGrid, out var zMap) && _zLevels.TryMapDown((waterGrid, zMap), out var below))
                _rebuild.Add(below);
        }

        foreach (var waterGrid in _rebuild)
        {
            Rebuild(waterGrid);
        }
    }

    /// <summary>
    /// Surface chunks lying on the grid, if any.
    /// </summary>
    public Dictionary<Vector2i, CEWaterSurfaceChunk>? GetSurfaces(EntityUid grid)
    {
        return _surfaces.GetValueOrDefault(grid);
    }

    /// <summary>
    /// Whether the tile shows the surface of the water below, and whether that water is sea.
    /// </summary>
    public bool TryGetSurface(EntityUid grid, Vector2i tile, out bool sea)
    {
        sea = false;
        if (!_surfaces.TryGetValue(grid, out var chunks)
            || !chunks.TryGetValue(CEWaterChunk.GetChunkIndices(tile), out var chunk))
            return false;

        var bit = 1UL << CEWaterChunk.GetIndex(tile);
        if ((chunk.Surface & bit) == 0)
            return false;

        sea = (chunk.Sea & bit) != 0;
        return true;
    }

    /// <summary>
    /// Works out the surfaces over one grid's water: open tiles of the level above, grouped into bodies.
    /// </summary>
    private void Rebuild(EntityUid waterGrid)
    {
        if (!_zMapQuery.TryComp(waterGrid, out var zMap)
            || !_zLevels.TryMapUp((waterGrid, zMap), out var above)
            || !_gridQuery.TryComp(above, out var aboveGrid))
            return;

        _surfaceTiles.Clear();
        _riverTiles.Clear();
        if (_water.GetChunks(waterGrid) is { } chunks)
        {
            foreach (var (chunkIndices, chunk) in chunks)
            {
                for (var i = 0; i < CEWaterChunk.Size * CEWaterChunk.Size; i++)
                {
                    if (chunk.Get(i) < CEWaterChunk.MaxDepth)
                        continue;

                    var tile = CEWaterChunk.GetTile(chunkIndices, i);
                    if (_map.TryGetTileRef(above, aboveGrid, tile, out var tileRef) && !tileRef.Tile.IsEmpty)
                        continue;

                    // The column goes on upwards: the level above draws its own water, and the surface on top of it.
                    if (_water.GetDepth(above, tile) > 0)
                        continue;

                    if ((chunk.River & (1UL << i)) != 0)
                        _riverTiles.Add(tile);
                    else
                        _surfaceTiles.Add(tile);
                }
            }
        }

        var surfaces = new Dictionary<Vector2i, CEWaterSurfaceChunk>();
        _visited.Clear();
        foreach (var start in _surfaceTiles)
        {
            if (!_visited.Add(start))
                continue;

            // One body of water: every surface tile reachable through its sides.
            _body.Clear();
            _frontier.Enqueue(start);
            while (_frontier.TryDequeue(out var tile))
            {
                _body.Add(tile);
                foreach (var side in Sides)
                {
                    var next = tile + side;
                    if (_surfaceTiles.Contains(next) && _visited.Add(next))
                        _frontier.Enqueue(next);
                }
            }

            var sea = _body.Count >= SeaTiles;
            foreach (var tile in _body)
            {
                var chunkIndices = CEWaterChunk.GetChunkIndices(tile);
                var chunk = surfaces.GetValueOrDefault(chunkIndices);
                var bit = 1UL << CEWaterChunk.GetIndex(tile);
                chunk.Surface |= bit;
                if (sea)
                    chunk.Sea |= bit;

                surfaces[chunkIndices] = chunk;
            }
        }

        foreach (var tile in _riverTiles)
        {
            var chunkIndices = CEWaterChunk.GetChunkIndices(tile);
            var chunk = surfaces.GetValueOrDefault(chunkIndices);
            chunk.Surface |= 1UL << CEWaterChunk.GetIndex(tile);
            surfaces[chunkIndices] = chunk;
        }

        if (surfaces.Count == 0)
            _surfaces.Remove(above);
        else
            _surfaces[above] = surfaces;
    }
}

/// <summary>
/// Which tiles of an 8x8 block show a water surface, and which of those belong to the sea.
/// </summary>
public record struct CEWaterSurfaceChunk(ulong Surface, ulong Sea);
