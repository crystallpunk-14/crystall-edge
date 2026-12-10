using Content.Server._CE.Objectives.Components;
using Content.Shared._CE.Character;
using Content.Shared._CE.Murk.Components;
using Content.Shared._CE.Objectives.Components;
using Content.Shared.GameTicking;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.StatusEffectNew;

namespace Content.Server._CE.Objectives.Systems;

/// <summary>
/// Handles progress for <see cref="CEObjectiveStatusEffectShareConditionComponent"/>.
/// </summary>
public sealed partial class CEObjectiveStatusEffectShareConditionSystem : EntitySystem
{
    [Dependency] private CECharacterSystem _character = default!;
    [Dependency] private CEObjectiveSystem _objectives = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    [SubscribeLocalEvent]
    private void OnGetProgress(Entity<CEObjectiveStatusEffectShareConditionComponent> ent, ref CEGetObjectiveProgressEvent args)
    {
        var living = 0;
        var affected = 0;
        var query = EntityQueryEnumerator<CECharacterComponent, MindComponent>();
        while (query.MoveNext(out _, out var character, out _))
        {
            if (character.Body is not { } body ||
                _character.GetBodyState(body) is not (CEBodyState.Alive or CEBodyState.Critical))
            {
                continue;
            }

            living++;

            if (_statusEffects.HasStatusEffect(body, ent.Comp.StatusEffect))
                affected++;
        }

        if (living == 0)
        {
            args.Progress = 0f;
            return;
        }

        var required = (int) MathF.Floor(living * ent.Comp.Share) + 1;
        args.Progress = MathF.Min(1f, (float) affected / required);
    }

    // The character of a late joiner appears only here.
    [SubscribeLocalEvent(after: [typeof(CECharacterSystem)])]
    private void OnPlayerSpawnComplete(PlayerSpawnCompleteEvent args)
    {
        RefreshAll();
    }

    [SubscribeLocalEvent]
    private void OnMobStateChanged(MobStateChangedEvent args)
    {
        RefreshAll();
    }

    [SubscribeLocalEvent]
    private void OnBodyStateChanged(ref CEBodyStateChangedEvent args)
    {
        RefreshAll();
    }

    // Keeps the shown progress current when a dark soul is gained or lost in the middle of a round.
    [SubscribeLocalEvent]
    private void OnMurkModifierApplied(Entity<CEMurkDissolvingModifierComponent> ent, ref StatusEffectAppliedEvent args)
    {
        RefreshAll();
    }

    [SubscribeLocalEvent]
    private void OnMurkModifierRemoved(Entity<CEMurkDissolvingModifierComponent> ent, ref StatusEffectRemovedEvent args)
    {
        RefreshAll();
    }

    private void RefreshAll()
    {
        var query = EntityQueryEnumerator<CEObjectiveStatusEffectShareConditionComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            _objectives.RefreshObjectiveProgress(uid);
        }
    }
}
