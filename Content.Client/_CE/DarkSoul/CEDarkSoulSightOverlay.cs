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
        var query = EntityManager.EntityQueryEnumerator<CEDarkSoulStatusEffectComponent, StatusEffectComponent>();
        while (query.MoveNext(out _, out _, out var effect))
        {
            if (effect.AppliedTo is { } body
                && EntityManager.TryGetComponent<TransformComponent>(body, out var xform)
                && xform.MapID == mapId)
            {
                targets.Add(body);
            }
        }
    }
}
