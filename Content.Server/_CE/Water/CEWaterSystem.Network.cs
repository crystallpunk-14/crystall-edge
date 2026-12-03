using Content.Shared._CE.Water;
using Robust.Shared.Enums;
using Robust.Shared.Player;

namespace Content.Server._CE.Water;

public sealed partial class CEWaterSystem
{
    private float _networkInterval;
    private float _networkAccumulator;

    private void UpdateNetwork(float frameTime)
    {
        _networkAccumulator += frameTime;
        if (_networkAccumulator < _networkInterval)
            return;

        _networkAccumulator = 0;

        var query = EntityQueryEnumerator<CEWaterGridComponent>();
        while (query.MoveNext(out var uid, out var water))
        {
            if (water.DirtyChunks.Count == 0)
                continue;

            var chunks = new Dictionary<Vector2i, CEWaterChunk?>(water.DirtyChunks.Count);
            foreach (var chunkIndices in water.DirtyChunks)
            {
                chunks[chunkIndices] = ToDepths(water, chunkIndices, water.Chunks.GetValueOrDefault(chunkIndices));
            }

            water.DirtyChunks.Clear();
            RaiseNetworkEvent(new CEWaterChunksUpdateEvent(GetNetEntity(uid), chunks));
        }
    }

    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs args)
    {
        if (args.NewStatus != SessionStatus.InGame)
            return;

        var query = EntityQueryEnumerator<CEWaterGridComponent>();
        while (query.MoveNext(out var uid, out var water))
        {
            if (water.Chunks.Count == 0 && water.Falls.Count == 0)
                continue;

            var chunks = new Dictionary<Vector2i, CEWaterChunk?>(water.Chunks.Count);
            foreach (var (chunkIndices, chunk) in water.Chunks)
            {
                chunks[chunkIndices] = ToDepths(water, chunkIndices, chunk);
            }

            // Water falling on through into a river below leaves no water in its chunk, only the fall.
            foreach (var tile in water.Falls.Keys)
            {
                var chunkIndices = CEWaterChunk.GetChunkIndices(tile);
                if (!chunks.ContainsKey(chunkIndices))
                    chunks[chunkIndices] = ToDepths(water, chunkIndices, null);
            }

            RaiseNetworkEvent(new CEWaterChunksUpdateEvent(GetNetEntity(uid), chunks), args.Session);
        }
    }

    /// <summary>
    /// Clients only need the visible depth of every tile, and the currents and falls rounded off.
    /// A chunk without water (<paramref name="chunk"/> null) may still have falls.
    /// </summary>
    private static CEWaterChunk? ToDepths(CEWaterGridComponent water, Vector2i chunkIndices, CEWaterMassChunk? chunk)
    {
        var depths = new CEWaterChunk();
        for (var i = 0; i < CEWaterChunk.Size * CEWaterChunk.Size; i++)
        {
            if (chunk != null)
                depths.Set(i, CEWaterChunk.DepthFromMass(chunk.Mass[i]));

            var tile = CEWaterChunk.GetTile(chunkIndices, i);
            if (TryGetCurrent(water, tile, out var current))
                depths.SetCurrent(i, current);

            if (water.Rivers.ContainsKey(tile))
                depths.River |= 1UL << i;

            if (water.Falls.TryGetValue(tile, out var fall))
                depths.SetFall(i, fall);
        }

        return depths.IsEmpty ? null : depths;
    }
}
