using Content.Server._CE.Procedural.Wildlands.Components;
using Content.Server.Administration;
using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared.Administration;
using Robust.Shared.Console;

namespace Content.Server._CE.Procedural.Wildlands.Commands;

/// <summary>
/// Tells how the wildlands of each station were generated: config, seed and the river system that came out.
/// </summary>
[AdminCommand(AdminFlags.Debug)]
public sealed partial class CEWildlandsInfoCommand : LocalizedEntityCommands
{
    public override string Command => "cewildlands";
    public override string Description => "Show how the wildlands were generated: config, seed and river system.";
    public override string Help => "cewildlands";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        var any = false;

        var stations = EntityManager.EntityQueryEnumerator<CEStationWildlandsComponent>();
        while (stations.MoveNext(out var station, out var wildlands))
        {
            any = true;
            var seed = wildlands.Seed is { } value ? value.ToString() : "not generated yet";
            shell.WriteLine($"{GetName(station)}: config {wildlands.Config}, seed {seed}");
        }

        var rivers = EntityManager.EntityQueryEnumerator<CEWildlandsRiversComponent>();
        while (rivers.MoveNext(out var map, out var info))
        {
            any = true;
            var level = EntityManager.TryGetComponent<CEZMapComponent>(map, out var zMap)
                ? $"level {zMap.Depth}"
                : GetName(map);

            if (info.Preset.Length == 0)
            {
                shell.WriteLine($"  rivers ({level}): none, no room for them");
                continue;
            }

            shell.WriteLine($"  rivers ({level}): {info.Preset}, main river {info.MainLength} tiles, " +
                            $"{info.Tributaries} of {info.PlannedTributaries} tributaries " +
                            $"({info.Waterfalls} falling from brooks on the hills), {info.WaterTiles} water tiles");
        }

        if (!any)
            shell.WriteLine("No wildlands on any station.");
    }

    private string GetName(EntityUid uid)
    {
        return EntityManager.GetComponent<MetaDataComponent>(uid).EntityName;
    }
}
