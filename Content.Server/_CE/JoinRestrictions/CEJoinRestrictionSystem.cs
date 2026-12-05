using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Server._CE.Humanoid;
using Content.Server.Chat.Managers;
using Content.Server.Preferences.Managers;
using Content.Shared._CE.JoinRestrictions;
using Content.Shared.CCVar;
using Content.Shared.GameTicking;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Mind;
using Content.Shared.Preferences;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Utility;

namespace Content.Server._CE.JoinRestrictions;

/// <summary>
/// Remembers which profile slots a player has joined with and refuses joins that break the restrictions.
/// </summary>
public sealed partial class CEJoinRestrictionSystem : CESharedJoinRestrictionSystem
{
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IServerPreferencesManager _preferences = default!;
    [Dependency] private CESpeciesRequirementsSystem _species = default!;
    [Dependency] private SharedMindSystem _mind = default!;

    public override void Initialize()
    {
        base.Initialize();

        _player.PlayerStatusChanged += OnPlayerStatusChanged;
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _player.PlayerStatusChanged -= OnPlayerStatusChanged;
    }

    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs args)
    {
        if (args.NewStatus == SessionStatus.InGame)
            SendUsedSlots(args.Session);
    }

    [SubscribeLocalEvent]
    private void OnSpawnComplete(PlayerSpawnCompleteEvent ev)
    {
        if (_config.GetCVar(CCVars.ICRandomCharacters)
            || !_preferences.TryGetCachedPreferences(ev.Player.UserId, out var preferences)
            || !_mind.TryGetMind(ev.Player.UserId, out var mind))
            return;

        var used = EnsureComp<CEUsedCharacterSlotComponent>(mind.Value);
        used.UserId = ev.Player.UserId;
        used.Slot = preferences.SelectedCharacterIndex;

        SendUsedSlots(ev.Player);
    }

    [SubscribeLocalEvent]
    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        // The minds holding the marks are about to be deleted.
        RaiseNetworkEvent(new CEUsedCharacterSlotsEvent(new HashSet<int>()), Filter.Broadcast());
    }

    /// <summary>
    /// Tells the player why they stay in the lobby if they can't join with their selected character.
    /// </summary>
    /// <returns>True if the player must not join with this profile.</returns>
    public bool TryRefuseJoin(ICommonSession session, HumanoidCharacterProfile profile)
    {
        int? slot = _preferences.TryGetCachedPreferences(session.UserId, out var preferences)
            ? preferences.SelectedCharacterIndex
            : null;

        var refusals = GetRefusals(session, profile, slot);
        if (refusals.Count == 0)
            return false;

        var reasons = string.Join("\n", refusals.Select(r => r.Message.ToString()));
        _chat.DispatchServerMessage(session, Loc.GetString("ce-join-refused-wait-in-lobby", ("reasons", reasons)));
        return true;
    }

    /// <summary>
    /// Lets the player join with any of their used characters again.
    /// </summary>
    /// <returns>How many marks were removed.</returns>
    public int ResetUsedSlots(NetUserId userId)
    {
        var count = 0;
        var query = EntityQueryEnumerator<CEUsedCharacterSlotComponent>();
        while (query.MoveNext(out var uid, out var used))
        {
            if (used.UserId != userId)
                continue;

            RemComp(uid, used);
            count++;
        }

        if (_player.TryGetSessionById(userId, out var session))
            SendUsedSlots(session);

        return count;
    }

    private HashSet<int> GetUsedSlots(NetUserId userId)
    {
        var slots = new HashSet<int>();
        var query = EntityQueryEnumerator<CEUsedCharacterSlotComponent>();
        while (query.MoveNext(out var used))
        {
            if (used.UserId == userId)
                slots.Add(used.Slot);
        }

        return slots;
    }

    private void SendUsedSlots(ICommonSession session)
    {
        RaiseNetworkEvent(new CEUsedCharacterSlotsEvent(GetUsedSlots(session.UserId)), session);
    }

    protected override bool IsSlotUsed(ICommonSession session, int slot)
    {
        return GetUsedSlots(session.UserId).Contains(slot);
    }

    protected override bool IsSpeciesAllowed(ICommonSession session,
        SpeciesPrototype species,
        HumanoidCharacterProfile profile,
        [NotNullWhen(false)] out FormattedMessage? reason)
    {
        return _species.IsAllowed(session, profile, out reason);
    }
}
