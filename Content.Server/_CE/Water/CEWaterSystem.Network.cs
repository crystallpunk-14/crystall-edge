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
                chunks[chunkIndices] = water.Chunks.TryGetValue(chunkIndices, out var chunk)
                    ? ToDepths(water, chunkIndices, chunk)
                    : null;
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
            if (water.Chunks.Count == 0)
                continue;

            var chunks = new Dictionary<Vector2i, CEWaterChunk?>(water.Chunks.Count);
            foreach (var (chunkIndices, chunk) in water.Chunks)
            {
                chunks[chunkIndices] = ToDepths(water, chunkIndices, chunk);
            }

            RaiseNetworkEvent(new CEWaterChunksUpdateEvent(GetNetEntity(uid), chunks), args.Session);
        }
    }

    /// <summary>
    /// Clients only need the visible depth of every tile, and the currents rounded off.
    /// </summary>
    private static CEWaterChunk? ToDepths(CEWaterGridComponent water, Vector2i chunkIndices, CEWaterMassChunk chunk)
    {
        var depths = new CEWaterChunk();
        for (var i = 0; i < chunk.Mass.Length; i++)
        {
            depths.Set(i, CEWaterChunk.DepthFromMass(chunk.Mass[i]));

            if (water.Currents.TryGetValue(CEWaterChunk.GetTile(chunkIndices, i), out var current))
                depths.SetCurrent(i, current);
        }

        return depths.IsEmpty ? null : depths;
    }
}
