using Content.Server.Administration;
using Content.Server.Administration.Logs;
using Content.Shared.Administration;
using Content.Shared.Database;
using Robust.Shared.Console;
using Robust.Shared.Player;

namespace Content.Server._CE.JoinRestrictions;

[AdminCommand(AdminFlags.Admin)]
public sealed partial class CEJoinUnlockCommand : LocalizedCommands
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private ISharedPlayerManager _players = default!;

    public override string Command => "joinunlock";
    public override string Description => "Lets a player join this round again with characters they have already played.";
    public override string Help => "Usage: joinunlock <player>";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 1)
        {
            shell.WriteError(Help);
            return;
        }

        // Player data, not sessions: the player may be disconnected.
        if (!_players.TryGetPlayerDataByUsername(args[0], out var data))
        {
            shell.WriteError($"Player '{args[0]}' not found.");
            return;
        }

        var count = _entities.System<CEJoinRestrictionSystem>().ResetUsedSlots(data.UserId);

        var admin = shell.Player?.Name ?? "Console";
        _adminLog.Add(LogType.AdminCommands,
            LogImpact.High,
            $"{admin} removed {count} used character marks of {args[0]}");

        shell.WriteLine($"Removed {count} used character marks of {args[0]}.");
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return args.Length == 1
            ? CompletionResult.FromHintOptions(CompletionHelper.SessionNames(players: _players),
                "Player name")
            : CompletionResult.Empty;
    }
}
