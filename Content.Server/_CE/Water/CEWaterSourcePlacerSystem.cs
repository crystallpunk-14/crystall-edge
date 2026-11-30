using Content.Shared._CE.Water;
using Robust.Shared.Map.Components;

namespace Content.Server._CE.Water;

/// <summary>
/// Turns placed <see cref="CEWaterSourcePlacerComponent"/> brushes into endless water sources, or rivers flowing the
/// way the brush faces. Runs on startup rather than map init, so it works on uninitialized maps while mapping too.
/// The spawn menu gives the brush its rotation before startup.
/// </summary>
public sealed partial class CEWaterSourcePlacerSystem : EntitySystem
{
    [Dependency] private CEWaterSystem _water = default!;
    [Dependency] private SharedMapSystem _map = default!;

    [SubscribeLocalEvent]
    private void OnStartup(Entity<CEWaterSourcePlacerComponent> ent, ref ComponentStartup args)
    {
        var xform = Transform(ent);
        if (xform.GridUid is { } gridUid && TryComp<MapGridComponent>(gridUid, out var grid))
        {
            var tile = _map.TileIndicesFor(gridUid, grid, xform.Coordinates);
            var depth = Math.Clamp(ent.Comp.Depth, (byte) 1, CEWaterChunk.MaxDepth);
            var mass = depth / (float) CEWaterChunk.MaxDepth;

            if (ent.Comp.RiverSpeed > 0f)
            {
                // Sprites face south unturned, and so does the arrow on the river brush.
                var direction = xform.LocalRotation.GetCardinalDir().ToVec();
                _water.SetRiver(gridUid, tile, mass, direction * ent.Comp.RiverSpeed);
            }
            else
            {
                _water.SetSource(gridUid, tile, mass);
            }
        }

        QueueDel(ent);
    }
}
