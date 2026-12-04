using System.Diagnostics.CodeAnalysis;
using Content.Server._CE.Achievements;
using Content.Server._CE.Roles;
using Content.Server._CE.Statistics;
using Content.Server.Administration.Logs;
using Content.Shared._CE.Character;
using Content.Shared.Database;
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
        if (mind.Comp.UserId is not { } userId)
            return false;

        _secretRoles.ReleaseSecretRoleSlot(mind);
        _adminLog.Add(LogType.Mind, LogImpact.Medium, $"Player {userId} left {ToPrettyString(mind):mind} for good");

        var name = mind.Comp.CharacterName;
        _mind.WipeMind(mind.Owner, mind.Comp);
        newMind = _mind.CreateMind(userId, name);
        return true;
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
        if (HasLeftLastCharacter(args.Player))
            args.Cancelled = true;
    }

    private bool HasLeftLastCharacter(NetUserId player)
    {
        return _character.TryGetCharacter(player, out var character) && character.Value.Comp2.UserId != player;
    }
}
