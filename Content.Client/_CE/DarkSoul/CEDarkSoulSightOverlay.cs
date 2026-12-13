using Content.Client._CE.SenseOverlay;
using Content.Shared._CE.DarkSoul;
using Content.Shared.StatusEffectNew.Components;
using Robust.Shared.Map;

namespace Content.Client._CE.DarkSoul;

public sealed class CEDarkSoulSightOverlay : CESenseOverlay
{
    protected override Color MarkColor { get; } = Color.FromHex("#a63dff");

    protected override void CollectTargets(MapId mapId, HashSet<EntityUid> targets)
    {
        var query = EntityManager.EntityQueryEnumerator<CEDarkSoulComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            // A soul held by a status effect belongs to whoever the effect is applied to.
            if (!EntityManager.TryGetComponent<StatusEffectComponent>(uid, out var effect))
            {
                if (xform.MapID == mapId)
                    targets.Add(uid);
            }
            else if (effect.AppliedTo is { } body
                     && EntityManager.TryGetComponent<TransformComponent>(body, out var bodyXform)
                     && bodyXform.MapID == mapId)
            {
                targets.Add(body);
            }
        }
    }
}
