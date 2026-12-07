using Content.Shared._CE.Trade;
using Content.Shared._CE.Trade.Components;
using Robust.Shared.Timing;

namespace Content.Shared._CE.EntityEffect.Conditions;

/// <summary>
/// Passes when the entity is a shop counter someone is trading at and no one but the user has taken it.
/// </summary>
public sealed partial class TradeCounterAwaitsShadow : CEEntityConditionBase<TradeCounterAwaitsShadow>
{
}

public sealed partial class CETradeCounterAwaitsShadowConditionSystem : CEEntityConditionSystem<TradeCounterAwaitsShadow>
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    [Dependency] private EntityQuery<CETradeCounterComponent> _counterQuery = default!;

    protected override void Condition(ref CEEntityConditionEvent<TradeCounterAwaitsShadow> args)
    {
        if (!_counterQuery.TryComp(args.Entity, out var counter))
            return;

        if (counter.Attendant is { } attendant && attendant != args.Args.Source && !TerminatingOrDeleted(attendant))
            return;

        args.Result = _ui.IsUiOpen(args.Entity, CETradeCounterUiKey.Key) || _timing.CurTime < counter.ServedUntil;
    }
}
