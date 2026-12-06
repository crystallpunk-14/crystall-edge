using Content.Server.Administration;
using Content.Shared._CE.Loot;
using Content.Shared._CE.Loot.Components;
using Content.Shared.Administration;
using Robust.Shared.Console;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Loot;

[AdminCommand(AdminFlags.Debug)]
public sealed partial class CELootSummaryCommand : LocalizedCommands
{
    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    public override string Command => "lootsummary";
    public override string Description => "Prints how loot groups were distributed across receivers of each station";
    public override string Help => "lootsummary";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        var stations = _entities.AllEntityQueryEnumerator<CEStationLootDistributionComponent>();
        while (stations.MoveNext(out var station, out var distribution))
        {
            shell.WriteLine($"Station {_entities.ToPrettyString(station)} (distributed: {distribution.Distributed})");

            var receiverCount = new Dictionary<ProtoId<CELootGroupPrototype>, int>();
            var receivers = _entities.AllEntityQueryEnumerator<CELootReceiverComponent>();
            while (receivers.MoveNext(out _, out var receiver))
            {
                foreach (var group in receiver.Weights.Keys)
                {
                    receiverCount[group] = receiverCount.GetValueOrDefault(group) + 1;
                }
            }

            foreach (var group in _proto.EnumeratePrototypes<CELootGroupPrototype>())
            {
                var count = receiverCount.GetValueOrDefault(group.ID);
                var placed = distribution.Placed.GetValueOrDefault(group.ID);
                var lost = distribution.Lost.GetValueOrDefault(group.ID);
                shell.WriteLine($"  {group.ID}: receivers {count}, placed {placed}, lost {lost}");
            }
        }
    }
}
