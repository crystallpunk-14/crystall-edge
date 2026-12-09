using Content.Server._CE.Power.Components;
using Content.Server.Power.NodeGroups;
using Content.Shared._CE.Power;
using Content.Shared.NodeContainer;
using Robust.Shared.Timing;

namespace Content.Server._CE.Power;

/// <summary>
/// Drives <see cref="CERelayComponent"/>: the contacts follow whether the coil network is powered, after a short delay.
/// The delay stops a relay feeding its own coil from reflooding the network every tick.
/// </summary>
public sealed partial class CERelaySystem : EntitySystem
{
    /// <summary>
    /// Shortest allowed delay, so loops through relays can't switch more than once per couple of ticks.
    /// </summary>
    private static readonly TimeSpan MinDelay = TimeSpan.FromSeconds(0.05);

    [Dependency] private CEPowerSystem _power = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private IGameTiming _timing = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<CERelayComponent, NodeContainerComponent>();
        while (query.MoveNext(out var uid, out var relay, out var nodeContainer))
        {
            var coil = IsCoilPowered(relay, nodeContainer);

            if (coil == relay.Energized)
            {
                relay.SwitchTime = null;
                continue;
            }

            if (relay.SwitchTime == null)
            {
                relay.SwitchTime = _timing.CurTime + TimeSpan.FromTicks(Math.Max(relay.Delay.Ticks, MinDelay.Ticks));
                continue;
            }

            if (_timing.CurTime < relay.SwitchTime)
                continue;

            Switch((uid, relay, nodeContainer), coil);
        }
    }

    private static bool IsCoilPowered(CERelayComponent relay, NodeContainerComponent nodeContainer)
    {
        return nodeContainer.Nodes.TryGetValue(relay.CoilNode, out var coil)
               && coil.NodeGroup is IBasePowerNet net
               && CEPowerSystem.IsPowered(net);
    }

    private void Switch(Entity<CERelayComponent, NodeContainerComponent> ent, bool energized)
    {
        ent.Comp1.Energized = energized;
        ent.Comp1.SwitchTime = null;

        _power.ToggleConnector((ent, ent.Comp2), energized != ent.Comp1.NormallyClosed);
        _appearance.SetData(ent, CERelayVisuals.Energized, energized);
    }
}
