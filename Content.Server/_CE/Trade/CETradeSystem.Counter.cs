using Content.Server._CE.Trade.Components;
using Content.Server.Station.Systems;
using Content.Shared._CE.DayCycle;
using Content.Shared._CE.EntityEffect;
using Content.Shared._CE.Trade;
using Content.Shared._CE.Trade.Components;
using Content.Shared._CE.Trade.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using System.Linq;

namespace Content.Server._CE.Trade;

public sealed partial class CETradeSystem
{
    [Dependency] private CEDayCycleSystem _dayCycle = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private IGameTiming _timing = default!;

    [Dependency] private EntityQuery<CETradeCounterComponent> _counterQuery = default!;

    [SubscribeLocalEvent]
    private void OnMarkerMapInit(Entity<CETradeCounterMarkerComponent> ent, ref MapInitEvent args)
    {
        if (_transform.GetMap(ent.Owner) is { } map && !_dayCycle.IsDayNow(map))
            SpawnCounter(ent);
    }

    [SubscribeLocalEvent]
    private void OnStartDay(CEStartDayEvent args)
    {
        var query = EntityQueryEnumerator<CETradeCounterComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var counter, out var xform))
        {
            if (xform.MapUid != args.MapUid)
                continue;

            if (GetPartyHost(uid) is { } host)
                RemComp<CETradePartyComponent>(host);

            SpawnAtPosition(counter.DissolveEffect, xform.Coordinates);
            QueueDel(uid);
        }
    }

    [SubscribeLocalEvent]
    private void OnCounterUiOpened(Entity<CETradeCounterComponent> ent, ref BoundUIOpenedEvent args)
    {
        // A new customer at an idle counter: whoever attended it last has no claim anymore.
        if (_timing.CurTime >= ent.Comp.ServedUntil && Ui.GetActors(ent.Owner, CETradeCounterUiKey.Key).Count() == 1)
            ent.Comp.Attendant = null;

        if (TryGetParty(ent, out var party))
            UpdateCounterState(ent, party);
    }

    [SubscribeLocalEvent]
    private void OnCounterUiClosed(Entity<CETradeCounterComponent> ent, ref BoundUIClosedEvent args)
    {
        ent.Comp.ServedUntil = _timing.CurTime + ent.Comp.Linger;
    }

    [SubscribeLocalEvent]
    private void OnListsRequest(Entity<CETradeCounterComponent> ent, ref CETradeListsRequestMessage args)
    {
        var message = new CETradeListsMessage(GetAvailableLists(args.Actor));
        Ui.ServerSendUiMessage(ent.Owner, CETradeCounterUiKey.Key, message, args.Actor);
    }

    [SubscribeLocalEvent]
    private void OnDealMessage(Entity<CETradeCounterComponent> ent, ref CETradeDealMessage args)
    {
        TryDeal(ent, args.Actor, args.Offer, args.Count);
    }

    private void SpawnCounters(EntityUid map)
    {
        var query = EntityQueryEnumerator<CETradeCounterMarkerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var marker, out var xform))
        {
            if (xform.MapUid == map)
                SpawnCounter((uid, marker));
        }
    }

    private void SpawnCounter(Entity<CETradeCounterMarkerComponent> marker)
    {
        if (marker.Comp.Spawned is { } old && !TerminatingOrDeleted(old))
            return;

        marker.Comp.Spawned = SpawnAttachedTo(marker.Comp.Counter, Transform(marker).Coordinates);
    }

    private EntityUid? GetPartyHost(EntityUid counter)
    {
        return _station.GetOwningStation(counter) ?? Transform(counter).MapUid;
    }

    /// <summary>
    /// The party the counter sells from. Rolled when first needed, so once per night however many maps
    /// and counters the station has.
    /// </summary>
    public bool TryGetParty(EntityUid counter, out Entity<CETradePartyComponent> party)
    {
        party = default;
        if (GetPartyHost(counter) is not { } host)
            return false;

        if (!TryComp<CETradePartyComponent>(host, out var comp))
        {
            comp = AddComp<CETradePartyComponent>(host);
            RollParty(comp);
        }

        party = (host, comp);
        return true;
    }

    private void RollParty(CETradePartyComponent party)
    {
        foreach (var offer in Proto.EnumeratePrototypes<CETradeOfferPrototype>())
        {
            if (!_random.Prob(offer.Chance))
                continue;

            var stock = offer.Stock?.Get(_random);
            if (stock <= 0)
                continue;

            var (pay, receive) = GetUnitPrices(offer);
            party.Offers[offer.ID] = new CETradePartyEntry { Stock = stock, Pay = pay, Receive = receive };
        }
    }

    public List<ProtoId<CETradeListPrototype>> GetAvailableLists(EntityUid user)
    {
        var lists = new List<CETradeListPrototype>();
        foreach (var list in Proto.EnumeratePrototypes<CETradeListPrototype>())
        {
            if (CanUseList(user, list))
                lists.Add(list);
        }

        lists.Sort((a, b) => a.Order.CompareTo(b.Order));

        var result = new List<ProtoId<CETradeListPrototype>>(lists.Count);
        foreach (var list in lists)
        {
            result.Add(list.ID);
        }

        return result;
    }

    private bool CanUseList(EntityUid user, CETradeListPrototype list)
    {
        var args = new CEEntityEffectArgs(EntityManager, user, null, Angle.Zero, 1f, user, null);
        foreach (var condition in list.Conditions)
        {
            if (!condition.Passes(args))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Makes up to <paramref name="count"/> deals on the offer, as many as the stock, coins and items allow.
    /// </summary>
    /// <returns>Number of deals made.</returns>
    public int TryDeal(EntityUid counter, EntityUid user, ProtoId<CETradeOfferPrototype> offerId, int count)
    {
        if (count <= 0 || !_counterQuery.TryComp(counter, out var comp))
            return 0;

        if (!Proto.TryIndex(offerId, out var offer)
            || !Proto.TryIndex(offer.List, out var list)
            || !CanUseList(user, list))
            return 0;

        if (!TryGetParty(counter, out var party) || !party.Comp.Offers.TryGetValue(offerId, out var entry))
            return 0;

        count = Math.Min(count, entry.Stock ?? MaxDealCount);
        count = Math.Min(count, MaxDealCount);
        if (count <= 0)
            return 0;

        var done = TryExchange(user, counter, counter, offer.Cost, offer.Reward, entry.Pay, entry.Receive, comp.TradeSound, count);
        if (done == 0 || entry.Stock == null)
            return done;

        entry.Stock -= done;
        party.Comp.Offers[offerId] = entry;
        UpdateOpenCounters(party);
        return done;
    }

    private void UpdateOpenCounters(Entity<CETradePartyComponent> party)
    {
        var query = EntityQueryEnumerator<CETradeCounterComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            if (Ui.IsUiOpen(uid, CETradeCounterUiKey.Key) && GetPartyHost(uid) == party.Owner)
                UpdateCounterState(uid, party);
        }
    }

    private void UpdateCounterState(EntityUid counter, CETradePartyComponent party)
    {
        Ui.SetUiState(counter, CETradeCounterUiKey.Key, new CETradeCounterState(new(party.Offers)));
    }
}
