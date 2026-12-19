using Content.Shared.Destructible;
using Robust.Shared.Analyzers;
using Robust.Shared.Spawners;

namespace Content.Shared._CE.EntityEffect.Systems;

public sealed partial class CEDestructionEffectSystem : EntitySystem
{

    [SubscribeLocalEvent]
    private void OnDespawn(Entity<CEDestructionEffectComponent> ent, ref TimedDespawnEvent args)
    {
        var effectArgs = new CEEntityEffectArgs(
            EntityManager,
            ent.Owner,
            null,
            Angle.Zero,
            0f,
            null,
            Transform(ent).Coordinates);

        foreach (var effect in ent.Comp.Effects)
        {
            effect.Effect(effectArgs);
        }
    }

    [SubscribeLocalEvent]
    private void OnDestructed(Entity<CEDestructionEffectComponent> ent, ref DestructionEventArgs args)
    {
        // Gibbing followed by destruction, as in tool refining, raises the event twice.
        if (EntityManager.IsQueuedForDeletion(ent))
            return;

        var effectArgs = new CEEntityEffectArgs(
            EntityManager,
            ent.Owner,
            null,
            Angle.Zero,
            0f,
            null,
            Transform(ent).Coordinates);

        foreach (var effect in ent.Comp.Effects)
        {
            effect.Effect(effectArgs);
        }
    }
}
