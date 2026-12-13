using System.Numerics;
using Content.Client._CE.SenseOverlay;
using Content.Shared._CE.Traces;
using Robust.Shared.Map;

namespace Content.Client._CE.Traces;

public sealed class CETraceSenseOverlay : CESenseOverlay
{
    protected override Color MarkColor { get; } = Color.FromHsv(new Vector4(205f / 360f, 0.4f, 1f, 1f));

    protected override void CollectTargets(MapId mapId, HashSet<EntityUid> targets)
    {
        // Every carrier, the star lying on a tile included, is outlined by its own sprite.
        var query = EntityManager.EntityQueryEnumerator<CETraceMarkerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID == mapId)
                targets.Add(uid);
        }
    }
}
