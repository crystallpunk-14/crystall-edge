using Content.Server.Administration;
using Content.Server.Chat.Systems;
using Content.Server.Popups;
using Content.Server.Suicide;
using Content.Shared.Chat;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Speech.Muting;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.Mobs;

/// <summary>
///     Handles performing crit-specific actions.
/// </summary>
public sealed partial class CritMobActionsSystem : EntitySystem
{
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private DeathgaspSystem _deathgasp = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PopupSystem _popupSystem = default!;
    [Dependency] private QuickDialogSystem _quickDialog = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;
    [Dependency] private SuicideSystem _suicide = default!; // CrystallEdge: succumbing kills

    private const int MaxLastWordsLength = 30;
    private static readonly ProtoId<DamageTypePrototype> AsphyxiationDamageType = "Asphyxiation"; // CrystallEdge: succumbing kills

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MobStateActionsComponent, CritSuccumbEvent>(OnSuccumb);
        SubscribeLocalEvent<MobStateActionsComponent, CritFakeDeathEvent>(OnFakeDeath);
        SubscribeLocalEvent<MobStateActionsComponent, CritLastWordsEvent>(OnLastWords);
    }

    private void OnSuccumb(EntityUid uid, MobStateActionsComponent component, CritSuccumbEvent args)
    {
        if (!TryComp<ActorComponent>(uid, out var actor) || !_mobState.IsCritical(uid))
            return;

        Kill(uid); // CrystallEdge: succumbing only kills, the dead stay in their body
        args.Handled = true;
    }

    // CrystallEdge: kill instead of ghosting
    private void Kill(EntityUid uid)
    {
        if (TryComp<DamageableComponent>(uid, out var damageable))
            _suicide.ApplyLethalDamage((uid, damageable), AsphyxiationDamageType);
    }
    // CrystallEdge end

    private void OnFakeDeath(EntityUid uid, MobStateActionsComponent component, CritFakeDeathEvent args)
    {
        if (!_mobState.IsCritical(uid))
            return;

        if (_statusEffects.HasEffectComp<MutedStatusEffectComponent>(uid))
        {
            _popupSystem.PopupEntity(Loc.GetString("fake-death-muted"), uid, uid);
            return;
        }

        args.Handled = _deathgasp.Deathgasp(uid);
    }

    private void OnLastWords(EntityUid uid, MobStateActionsComponent component, CritLastWordsEvent args)
    {
        if (!TryComp<ActorComponent>(uid, out var actor))
            return;

        _quickDialog.OpenDialog(actor.PlayerSession, Loc.GetString("action-name-crit-last-words"), "",
            (string lastWords) =>
            {
                // if a person is gibbed/deleted, they can't say last words
                if (Deleted(uid))
                    return;

                // Intentionally does not check for muteness
                if (actor.PlayerSession.AttachedEntity != uid
                    || !_mobState.IsCritical(uid))
                    return;

                if (lastWords.Length > MaxLastWordsLength)
                {
                    lastWords = lastWords.Substring(0, MaxLastWordsLength);
                }
                lastWords += "...";

                _chat.TrySendInGameICMessage(uid, lastWords, InGameICChatType.Whisper, ChatTransmitRange.Normal, checkRadioPrefix: false, ignoreActionBlocker: true);
                Kill(uid); // CrystallEdge: last words only kill
            });

        args.Handled = true;
    }
}
