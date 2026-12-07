using System.Diagnostics.CodeAnalysis;
using Content.Server._CE.Achievements;
using Content.Server._CE.Roles;
using Content.Server._CE.Statistics;
using Content.Server.Administration.Logs;
using Content.Server.Ghost;
using Content.Shared._CE.Character;
using Content.Shared.Database;
using Content.Shared.Ghost.Components;
using Content.Shared.Mind;
using Robust.Shared.Network;

namespace Content.Server._CE.Limbo;

/// <summary>
/// Everything about a player leaving their character for good. A left character is told apart by its mind
/// having no player anymore.
/// </summary>
public sealed partial class CELimboSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private CECharacterSystem _character = default!;
    [Dependency] private CESecretRoleSelectionSystem _secretRoles = default!;
    [Dependency] private SharedMindSystem _mind = default!;

    /// <summary>
    /// Takes the player out of this mind for good: its secret role slot is freed and the player gets a new mind,
    /// which the caller has to put into an entity. The old mind stays for the round end.
    /// </summary>
    /// <returns>False if the mind has no player to take out.</returns>
    public bool TryDepart(Entity<MindComponent> mind, [NotNullWhen(true)] out Entity<MindComponent>? newMind)
    {
        newMind = null;
        // On server shutdown the player data is gone before the bodies are.
        if (mind.Comp.UserId is not { } userId || !_player.TryGetPlayerData(userId, out _))
            return false;

        _secretRoles.ReleaseSecretRoleSlot(mind);
        _adminLog.Add(LogType.Mind, LogImpact.Medium, $"Player {userId} left {ToPrettyString(mind):mind} for good");

        var name = mind.Comp.CharacterName;
        _mind.WipeMind(mind.Owner, mind.Comp);
        newMind = _mind.CreateMind(userId, name);
        return true;
    }

    // Every ghost attempt comes through here; unhandled ones make an ordinary observer.
    [SubscribeLocalEvent]
    private void OnGhostAttempt(GhostAttemptHandleEvent args)
    {
        if (args.Handled)
            return;

        var mind = new Entity<MindComponent>(args.MindId, args.Mind);

        // A soul leaves limbo only through the portals, unless an admin forces it out.
        if (mind.Comp.OwnedEntity is { } soul && HasComp<CELimboSoulComponent>(soul))
        {
            args.Handled = true;
            if (args.CEReason != CEGhostReason.ForceGhost)
                return;

            _ghost.SpawnGhost((mind.Owner, mind.Comp), _gameTicker.GetObserverSpawnPoint());
            QueueDel(soul);
            args.Result = true;
            return;
        }

        // The upstream refusal and its message follow.
        if (mind.Comp.PreventGhosting && !args.Forced)
            return;

        // Suicide only kills.
        if (args.CEReason == CEGhostReason.Suicide)
        {
            args.Handled = true;
            args.Result = true;
            return;
        }

        // Ghost roles, admin bodies and those who already are ghosts have no character to leave.
        if (!HasComp<CECharacterComponent>(mind) || HasComp<GhostComponent>(mind.Comp.OwnedEntity))
            return;

        if (args.CEReason == CEGhostReason.ForceGhost)
        {
            var body = mind.Comp.CurrentEntity;
            if (!TryDepart(mind, out var newMind))
                return;

            var observer = (newMind.Value.Owner, newMind.Value.Comp);
            if (body != null)
                _ghost.SpawnGhost(observer, body.Value);
            else
                _ghost.SpawnGhost(observer);
        }
        else
        {
            var reason = args.CEReason == CEGhostReason.Murk ? CELimboReason.Murk : CELimboReason.Death;
            if (!SendToLimbo(mind, reason))
                return;
        }

        args.Handled = true;
        args.Result = true;
    }

    [SubscribeLocalEvent]
    private void OnBodyLost(ref CEBodyLostEvent args)
    {
        if (!HasComp<CECharacterComponent>(args.Mind) || HasComp<GhostComponent>(args.Body))
            return;

        args.Handled = SendToLimbo(args.Mind, CELimboReason.Death, args.Body);
    }

    [SubscribeLocalEvent]
    private void OnAchievementAttempt(ref CEAchievementAttemptEvent args)
    {
        if (HasLeftLastCharacter(args.Player))
            args.Cancelled = true;
    }

    // Statistics gained before leaving are already buffered and stay; only new ones are refused.
    [SubscribeLocalEvent]
    private void OnStatisticAttempt(ref CEStatisticAttemptEvent args)
    {
        if (!args.CountsAfterLeaving && HasLeftLastCharacter(args.Player))
            args.Cancelled = true;
    }

    private bool HasLeftLastCharacter(NetUserId player)
    {
        return _character.TryGetCharacter(player, out var character) && character.Value.Comp2.UserId != player;
    }
}

/// <summary>
/// Why a ghost attempt is made, where it changes what happens to the player.
/// </summary>
public enum CEGhostReason : byte
{
    None,
    Murk,
    Suicide,
    ForceGhost,
}

/// <summary>
/// The body holding a player's mind is being deleted. Unhandled, the player becomes an ordinary ghost.
/// </summary>
[ByRefEvent]
public record struct CEBodyLostEvent(Entity<MindComponent> Mind, EntityUid Body, bool Handled = false);
