using Content.Server.Administration;
using Content.Shared._CE.Water;
using Content.Shared.Administration;
using Robust.Shared.Console;
using Robust.Shared.Map.Components;

namespace Content.Server._CE.Water.Commands;

/// <summary>
/// Shared helpers for the water commands: they act on a square of tiles around the player.
/// </summary>
internal static class CEWaterCommandHelpers
{
    public static bool TryGetPlayerTile(
        IConsoleShell shell,
        IEntityManager entities,
        out EntityUid grid,
        out Vector2i tile)
    {
        grid = default;
        tile = default;

        if (shell.Player?.AttachedEntity is not { } player)
        {
            shell.WriteError("You need to be attached to an entity.");
            return false;
        }

        var xform = entities.GetComponent<TransformComponent>(player);
        if (xform.GridUid is not { } gridUid || !entities.TryGetComponent<MapGridComponent>(gridUid, out var gridComp))
        {
            shell.WriteError("You are not on a grid.");
            return false;
        }

        grid = gridUid;
        tile = entities.System<SharedMapSystem>().TileIndicesFor(gridUid, gridComp, xform.Coordinates);
        return true;
    }

    public static bool TryParseRadius(IConsoleShell shell, string[] args, int index, int fallback, out int radius)
    {
        radius = fallback;
        if (args.Length <= index)
            return true;

        if (int.TryParse(args[index], out radius) && radius >= 0)
            return true;

        shell.WriteError($"Bad radius: {args[index]}");
        return false;
    }
}

[AdminCommand(AdminFlags.Mapping)]
public sealed partial class CEWaterFillCommand : LocalizedEntityCommands
{
    [Dependency] private CEWaterSystem _water = default!;

    public override string Command => "cewater-fill";
    public override string Description => "Set water depth (0-7) on a square of tiles around you.";
    public override string Help => "cewater-fill <depth> [radius=0]";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length is < 1 or > 2 || !byte.TryParse(args[0], out var depth) || depth > CEWaterChunk.MaxDepth)
        {
            shell.WriteError(Help);
            return;
        }

        if (!CEWaterCommandHelpers.TryParseRadius(shell, args, 1, 0, out var radius)
            || !CEWaterCommandHelpers.TryGetPlayerTile(shell, EntityManager, out var grid, out var center))
            return;

        for (var x = -radius; x <= radius; x++)
        {
            for (var y = -radius; y <= radius; y++)
            {
                _water.SetDepth(grid, center + new Vector2i(x, y), depth);
            }
        }
    }
}

[AdminCommand(AdminFlags.Mapping)]
public sealed partial class CEWaterDrainCommand : LocalizedEntityCommands
{
    [Dependency] private CEWaterSystem _water = default!;

    public override string Command => "cewater-drain";
    public override string Description => "Remove water and water sources from a square of tiles around you.";
    public override string Help => "cewater-drain [radius=2]";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length > 1
            || !CEWaterCommandHelpers.TryParseRadius(shell, args, 0, 2, out var radius)
            || !CEWaterCommandHelpers.TryGetPlayerTile(shell, EntityManager, out var grid, out var center))
            return;

        for (var x = -radius; x <= radius; x++)
        {
            for (var y = -radius; y <= radius; y++)
            {
                var tile = center + new Vector2i(x, y);
                _water.SetSource(grid, tile, null);
                _water.SetDepth(grid, tile, 0);
            }
        }
    }
}

[AdminCommand(AdminFlags.Mapping)]
public sealed partial class CEWaterSourceCommand : LocalizedEntityCommands
{
    [Dependency] private CEWaterSystem _water = default!;

    public override string Command => "cewater-source";
    public override string Description =>
        "Make a square of tiles around you endless water sources holding the given depth (1-7), e.g. an ocean. "
        + "Depth 0 turns sources back into ordinary water.";
    public override string Help => "cewater-source <depth> [radius=0]";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length is < 1 or > 2 || !byte.TryParse(args[0], out var depth) || depth > CEWaterChunk.MaxDepth)
        {
            shell.WriteError(Help);
            return;
        }

        if (!CEWaterCommandHelpers.TryParseRadius(shell, args, 1, 0, out var radius)
            || !CEWaterCommandHelpers.TryGetPlayerTile(shell, EntityManager, out var grid, out var center))
            return;

        float? mass = depth == 0 ? null : depth / (float) CEWaterChunk.MaxDepth;
        for (var x = -radius; x <= radius; x++)
        {
            for (var y = -radius; y <= radius; y++)
            {
                _water.SetSource(grid, center + new Vector2i(x, y), mass);
            }
        }
    }
}

[AdminCommand(AdminFlags.Debug)]
public sealed partial class CEWaterStatsCommand : LocalizedEntityCommands
{
    [Dependency] private CEWaterSystem _water = default!;

    public override string Command => "cewater-stats";
    public override string Description => "Show simulated water tiles and the water on your grid.";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        shell.WriteLine($"Active water tiles (all grids): {_water.GetActiveTileCount()}");

        if (!CEWaterCommandHelpers.TryGetPlayerTile(shell, EntityManager, out var grid, out var tile))
            return;

        var total = _water.GetTotalMass(grid);
        var sources = _water.GetSourceCount(grid);
        shell.WriteLine($"Water on this grid (full tiles): {total:0.##}, endless sources: {sources}");
        var source = _water.IsSource(grid, tile) ? ", endless source" : "";
        var mass = _water.GetMass(grid, tile);
        shell.WriteLine($"Under you: mass {mass:0.###}, depth {_water.GetDepth(grid, tile)}/7{source}");
    }
}
