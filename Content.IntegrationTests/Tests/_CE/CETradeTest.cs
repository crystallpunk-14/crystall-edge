#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Server._CE.Trade;
using Content.Server._CE.Trade.Components;
using Content.Shared._CE.Currency;
using Content.Shared._CE.DayCycle;
using Content.Shared._CE.EntityEffect;
using Content.Shared._CE.Trade;
using Content.Shared._CE.Trade.Components;
using Content.Shared._CE.Trade.Prototypes;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mind;
using Content.Shared.Roles;
using Content.Shared.Roles.Components;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._CE;

[TestFixture]
public sealed class CETradeTest
{
    private static readonly EntProtoId Table = "CETradeDiscountCarpet";
    private static readonly EntProtoId Human = "CEMobHuman";
    private static readonly EntProtoId Money = "CECoinPlatinum10";
    private static readonly EntProtoId Marker = "CETradeCounterMarker";

    [Test]
    public async Task DiscountCarpet()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var protoMan = server.ResolveDependency<IPrototypeManager>();

        var map = await pair.CreateTestMap();
        var table = EntityUid.Invalid;
        var buyer = EntityUid.Invalid;
        var soldSlot = 0;

        await server.WaitAssertion(() =>
        {
            var trade = entMan.System<CETradeSystem>();
            table = entMan.SpawnEntity(Table, new EntityCoordinates(map.Grid.Owner, new Vector2(0.5f, 0.5f)));
            var tableEnt = (table, entMan.GetComponent<CETradeTableComponent>(table));

            for (var i = 0; i < tableEnt.Item2.Slots.Count; i++)
            {
                Assert.That(trade.TryRestock(tableEnt), $"Restock {i} should fill an empty slot");
            }

            Assert.That(trade.TryRestock(tableEnt), Is.False, "A full table can't be restocked");
            Assert.That(trade.HasFreeSlot(tableEnt), Is.False);

            var offers = Offers(entMan, table);
            Assert.That(offers.Select(o => o.Comp.Slot).Distinct().Count(), Is.EqualTo(offers.Count), "Each offer takes its own slot");

            foreach (var offer in offers)
            {
                Assert.That(trade.GetPreview(offer.Comp), Is.Not.Null, $"{entMan.ToPrettyString(offer)} must have something to show");
                Assert.That(offer.Comp.PayPrice, Is.GreaterThan(0), "Only purchases are discounted");
                Assert.That(offer.Comp.Cost, Is.Empty);
                Assert.That(offer.Comp.ReceivePrice, Is.Zero);

                var proto = protoMan.EnumeratePrototypes<CETradeOfferPrototype>()
                    .First(p => p.List == "General"
                        && p.Cost.Count == 0
                        && trade.GetOfferName(p) == entMan.GetComponent<MetaDataComponent>(offer).EntityName);
                Assert.That(offer.Comp.PayPrice, Is.LessThanOrEqualTo(trade.GetPrices(proto).Pay));
            }

            buyer = entMan.SpawnEntity(Human, new EntityCoordinates(map.Grid.Owner, new Vector2(1.5f, 0.5f)));
            var buy = offers[0];
            Assert.That(trade.TryTrade(buy, buyer), Is.False, "Can't buy without money");

            var coins = entMan.SpawnEntity(Money, entMan.GetComponent<TransformComponent>(buyer).Coordinates);
            entMan.System<SharedHandsSystem>().TryPickupAnyHand(buyer, coins);

            soldSlot = buy.Comp.Slot;
            Assert.That(trade.TryTrade(buy, buyer), "Should buy with enough money");
        });

        await server.WaitRunTicks(1);

        await server.WaitAssertion(() =>
        {
            var trade = entMan.System<CETradeSystem>();
            var tableEnt = (table, entMan.GetComponent<CETradeTableComponent>(table));

            Assert.That(trade.HasFreeSlot(tableEnt), Is.False, "A sold slot isn't refilled the same night");
            Assert.That(trade.TryRestock(tableEnt), Is.False);

            entMan.EventBus.RaiseEvent(EventSource.Local, new CEStartNightEvent(map.MapUid));

            Assert.That(trade.TryRestock(tableEnt), "The next night the slot is free again");
            Assert.That(Offers(entMan, table).Select(o => o.Comp.Slot), Does.Contain(soldSlot));
            Assert.That(trade.TryClearOne(tableEnt), "Clearing a stocked table should remove an offer");
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task OfferPrototypes()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var protoMan = server.ResolveDependency<IPrototypeManager>();

        await server.WaitAssertion(() =>
        {
            var trade = server.EntMan.System<CETradeSystem>();

            foreach (var offer in protoMan.EnumeratePrototypes<CETradeOfferPrototype>())
            {
                if (offer.Reward.Count > 0)
                    continue;

                // An order without a stock pays out coins forever.
                Assert.That(offer.Stock, Is.Not.Null, $"{offer.ID} has unlimited stock");

                if (offer.Preview == null)
                    Assert.That(trade.GetPreview(offer, 25), Is.EqualTo(new EntProtoId("CECoinSilver1")), $"{offer.ID} should look like coins");
            }
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ListAccessFollowsJob()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var protoMan = server.ResolveDependency<IPrototypeManager>();

        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var mind = entMan.System<SharedMindSystem>();
            var role = entMan.System<SharedRoleSystem>();

            var user = entMan.SpawnEntity(Human, new EntityCoordinates(map.Grid.Owner, new Vector2(0.5f, 0.5f)));
            var mindId = mind.CreateMind(null);
            mind.TransferTo(mindId, user);

            Assert.That(Available(), Is.EquivalentTo(new[] { "General" }));

            role.MindAddJobRole(mindId, jobPrototype: "CESheriff");
            Assert.That(Available(), Is.EquivalentTo(new[] { "General", "Guard", "Sheriff" }));

            role.MindRemoveRole<JobRoleComponent>(mindId.Owner);
            role.MindAddJobRole(mindId, jobPrototype: "CEGovernor");
            Assert.That(Available(), Is.EquivalentTo(new[] { "General", "Governor", "Guard", "Engineering", "Hospital", "Tavern" }));

            List<string> Available()
            {
                var args = new CEEntityEffectArgs(entMan, user, null, Angle.Zero, 1f, user, null);
                return protoMan.EnumeratePrototypes<CETradeListPrototype>()
                    .Where(list => list.Conditions.All(condition => condition.Passes(args)))
                    .Select(list => list.ID)
                    .ToList();
            }
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task CounterPartyAndDeals()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var protoMan = server.ResolveDependency<IPrototypeManager>();

        var map = await pair.CreateTestMap();
        var marker = EntityUid.Invalid;
        var counter = EntityUid.Invalid;
        var rotation = Angle.FromDegrees(90);

        // A test map has no day cycle and counts as night.
        await server.WaitPost(() =>
        {
            marker = entMan.SpawnAttachedTo(Marker, new EntityCoordinates(map.Grid.Owner, new Vector2(0.5f, 0.5f)), rotation: rotation);
        });

        await server.WaitAssertion(() =>
        {
            var trade = entMan.System<CETradeSystem>();
            var currency = entMan.System<CESharedCurrencySystem>();

            var spawned = entMan.GetComponent<CETradeCounterMarkerComponent>(marker).Spawned;
            Assert.That(spawned, Is.Not.Null, "The marker spawns a counter at night");
            counter = spawned.Value;
            Assert.That(entMan.GetComponent<TransformComponent>(counter).LocalRotation.Theta, Is.EqualTo(rotation.Theta).Within(0.01));

            Assert.That(trade.TryGetParty(counter, out var party));
            foreach (var offer in protoMan.EnumeratePrototypes<CETradeOfferPrototype>())
            {
                if (offer.Chance >= 1f && offer.Stock == null)
                    Assert.That(party.Comp.Offers.ContainsKey(offer.ID), $"{offer.ID} is in every party");

                if (!party.Comp.Offers.TryGetValue(offer.ID, out var entry))
                    continue;

                Assert.That(entry.Stock == null, Is.EqualTo(offer.Stock == null), offer.ID);
                Assert.That(entry.Stock ?? 1, Is.GreaterThan(0), offer.ID);
                Assert.That(entry.Pay > 0, Is.EqualTo(offer.Cost.Count == 0), offer.ID);
                Assert.That(entry.Receive > 0, Is.EqualTo(offer.Reward.Count == 0), offer.ID);
            }

            var buyer = entMan.SpawnEntity(Human, new EntityCoordinates(map.Grid.Owner, new Vector2(1.5f, 0.5f)));
            var purchase = protoMan.EnumeratePrototypes<CETradeOfferPrototype>()
                .First(p => p.List == "General" && p.Cost.Count == 0 && p.Reward.Count > 0 && p.Chance >= 1f && p.Stock == null);

            Assert.That(trade.TryDeal(counter, buyer, purchase.ID, 1), Is.Zero, "Can't buy without money");

            var coins = entMan.SpawnEntity(Money, entMan.GetComponent<TransformComponent>(buyer).Coordinates);
            entMan.System<SharedHandsSystem>().TryPickupAnyHand(buyer, coins);

            var price = party.Comp.Offers[purchase.ID].Pay;
            var money = currency.GetPriceTotal(buyer);
            Assert.That(trade.TryDeal(counter, buyer, purchase.ID, 3), Is.EqualTo(3), "Several are bought at once");
            // Change that didn't fit the buyer's inventory is on the floor.
            Assert.That(currency.GetPriceTotal(buyer), Is.LessThanOrEqualTo(money - CETradeSystem.GetTotal(price, 3)));

            // Limited stock is spent and not exceeded.
            var limited = party.Comp.Offers[purchase.ID] with { Stock = 2 };
            party.Comp.Offers[purchase.ID] = limited;
            Assert.That(trade.TryDeal(counter, buyer, purchase.ID, 5), Is.EqualTo(2));
            Assert.That(party.Comp.Offers[purchase.ID].Stock, Is.Zero);
            Assert.That(trade.TryDeal(counter, buyer, purchase.ID, 1), Is.Zero, "Sold out");

            var foreign = protoMan.EnumeratePrototypes<CETradeOfferPrototype>()
                .First(p => p.List == "Sheriff" && p.Cost.Count == 0);
            party.Comp.Offers[foreign.ID] = new CETradePartyEntry { Pay = 1 };
            Assert.That(trade.GetAvailableLists(buyer).Select(l => l.Id), Is.EqualTo(new[] { "General" }));
            Assert.That(trade.TryDeal(counter, buyer, foreign.ID, 1), Is.Zero, "Another's list can't be used");

            entMan.EventBus.RaiseEvent(EventSource.Local, new CEStartDayEvent(map.MapUid));
            Assert.That(entMan.HasComponent<CETradePartyComponent>(party.Owner), Is.False, "The party ends at dawn");
        });

        await server.WaitRunTicks(1);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.EntityExists(counter), Is.False, "The counter dissolves at dawn");

            entMan.EventBus.RaiseEvent(EventSource.Local, new CEStartNightEvent(map.MapUid));
            var next = entMan.GetComponent<CETradeCounterMarkerComponent>(marker).Spawned;
            Assert.That(next, Is.Not.Null.And.Not.EqualTo(counter), "A new counter appears at sunset");
            Assert.That(entMan.EntityExists(next.Value));
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// No order may pay more than the counter itself charges for what it asks, or coins could be printed
    /// by buying and selling back. Barters count as one more way to get items.
    /// Discount carpets are left out on purpose: they sell once per slot a night.
    /// </summary>
    [Test]
    public async Task NoResaleProfit()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var protoMan = server.ResolveDependency<IPrototypeManager>();

        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var trade = entMan.System<CETradeSystem>();
            var offers = protoMan.EnumeratePrototypes<CETradeOfferPrototype>().OrderBy(o => o.ID).ToList();

            // Everything the counter can hand out and what in coins it takes to get it.
            var sources = new List<(string Offer, HashSet<EntityUid> Items, double Price)>();

            foreach (var offer in offers.Where(o => o.Cost.Count == 0))
            {
                sources.Add((offer.ID, Give(offer), trade.GetUnitPrices(offer).Pay));
            }

            var barters = offers.Where(o => o.Cost.Count > 0 && o.Reward.Count > 0).ToList();
            while (barters.RemoveAll(barter =>
                   {
                       if (!TryGetCheapest(barter, out var price, out _))
                           return false;

                       sources.Add((barter.ID, Give(barter), price));
                       return true;
                   }) > 0)
            {
            }

            var holes = new List<string>();
            foreach (var order in offers.Where(o => o.Reward.Count == 0))
            {
                var receive = trade.GetPrices(order).Receive;
                if (TryGetCheapest(order, out var price, out var from) && receive > price)
                    holes.Add($"{order.ID} pays {receive}, its goods cost {price:0.##} ({from})");
            }

            Assert.That(holes, Is.Empty, string.Join('\n', holes));

            // The cheapest way to buy everything the offer asks for, if the counter has it all.
            bool TryGetCheapest(CETradeOfferPrototype offer, out double total, out string from)
            {
                total = 0;
                var used = new List<string>();
                from = string.Empty;

                foreach (var cost in offer.Cost)
                {
                    var best = double.MaxValue;
                    var bestOffer = string.Empty;
                    foreach (var (id, items, price) in sources)
                    {
                        // Share of one purchase that a single fulfilment of the requirement takes.
                        var share = cost.TryGetPieces(protoMan, out _, out var pieces)
                            ? (double) pieces / cost.CountPieces(entMan, items)
                            : cost.CheckRequirement(entMan, protoMan, items) ? 1 : double.PositiveInfinity;

                        if (price * share >= best)
                            continue;

                        best = price * share;
                        bestOffer = id;
                    }

                    if (best == double.MaxValue)
                        return false;

                    total += best;
                    used.Add(bestOffer);
                }

                from = string.Join(", ", used);
                return true;
            }

            HashSet<EntityUid> Give(CETradeOfferPrototype offer)
            {
                var given = new List<EntityUid>();
                foreach (var reward in offer.Reward)
                {
                    reward.Give(entMan, map.MapCoords, given);
                }

                var result = new HashSet<EntityUid>();
                foreach (var uid in given)
                {
                    AddWithContents(uid, result);
                }

                return result;
            }

            void AddWithContents(EntityUid uid, HashSet<EntityUid> result)
            {
                result.Add(uid);
                if (!entMan.TryGetComponent<ContainerManagerComponent>(uid, out var manager))
                    return;

                foreach (var container in manager.Containers.Values)
                {
                    foreach (var contained in container.ContainedEntities)
                    {
                        AddWithContents(contained, result);
                    }
                }
            }
        });

        await pair.CleanReturnAsync();
    }

    private static List<Entity<CETradeOfferComponent>> Offers(IEntityManager entMan, EntityUid table)
    {
        var result = new List<Entity<CETradeOfferComponent>>();
        var children = entMan.GetComponent<TransformComponent>(table).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (entMan.TryGetComponent<CETradeOfferComponent>(child, out var offer) && !entMan.IsQueuedForDeletion(child))
                result.Add((child, offer));
        }

        return result;
    }
}
