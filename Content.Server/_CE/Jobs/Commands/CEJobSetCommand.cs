using Content.Server.Administration;
using Content.Server.Administration.Logs;
using Content.Shared._CE.Character;
using Content.Shared.Administration;
using Content.Shared.Database;
using Content.Shared.Roles;
using Robust.Shared.Console;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Jobs.Commands;

[AdminCommand(AdminFlags.Fun)]
public sealed partial class CEJobSetCommand : LocalizedCommands
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private ISharedPlayerManager _players = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    public override string Command => "jobset";
    public override string Description => "Changes the job of a player's character: job role, station job slots and crew manifest. Items, keys, skills and secret roles are left as they are.";
    public override string Help => "Usage: jobset <player> <jobId>";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 2)
        {
            shell.WriteError($"Wrong number of arguments! {Help}");
            return;
        }

        if (!_players.TryGetUserId(args[0], out var userId))
        {
            shell.WriteError($"Player '{args[0]}' not found.");
            return;
        }

        if (!_entities.System<CECharacterSystem>().TryGetCharacter(userId, out var character))
        {
            shell.WriteError($"Player '{args[0]}' has no character in this round.");
            return;
        }

        var jobId = new ProtoId<JobPrototype>(args[1]);

        if (!_entities.System<CEJobChangeSystem>().TryChangeJob(character.Value.Owner, jobId, out var error))
        {
            shell.WriteError(error);
            return;
        }

        var admin = shell.Player?.Name ?? "Console";
        _adminLog.Add(LogType.AdminCommands,
            LogImpact.High,
            $"{admin} set job of {args[0]} to {jobId}");

        shell.WriteLine($"Successfully set job '{args[1]}' for player '{args[0]}'.");
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        if (args.Length == 1)
        {
            return CompletionResult.FromHintOptions(
                CompletionHelper.SessionNames(players: _players),
                "Player name");
        }

        if (args.Length == 2)
        {
            return CompletionResult.FromHintOptions(
                CompletionHelper.PrototypeIDs<JobPrototype>(proto: _proto),
                "Job prototype ID");
        }

        return CompletionResult.Empty;
    }
}
