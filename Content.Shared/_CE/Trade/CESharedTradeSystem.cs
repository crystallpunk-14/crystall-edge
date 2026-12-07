using Content.Shared._CE.Currency;
using Content.Shared._CE.ResourceManager;
using Content.Shared._CE.Trade.Components;
using Content.Shared._CE.Trade.Prototypes;
using Content.Shared._CE.Trade.Rewards;
using Content.Shared.Examine;
using Content.Shared.Guidebook;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Storage;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Shared._CE.Trade;

public abstract partial class CESharedTradeSystem : EntitySystem
{
    [Dependency] protected IPrototypeManager Proto = default!;
    [Dependency] protected CESharedCurrencySystem Currency = default!;
    [Dependency] protected SharedUserInterfaceSystem Ui = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private CEEconomySystem _economy = default!;
    [Dependency] private MetaDataSystem _meta = default!;
    [Dependency] private IRobustRandom _random = default!;

    [Dependency] private EntityQuery<StorageComponent> _storageQuery = default!;
    [Dependency] private EntityQuery<CETradeOfferComponent> _offerQuery = default!;
    [Dependency] private EntityQuery<CETradeDiscountTableComponent> _discountQuery = default!;

    /// <summary>
    /// Most deals one <see cref="CETradeDealMessage"/> can make, bounds the work it causes.
    /// </summary>
    public const int MaxDealCount = 100;

    private static readonly (EntProtoId Proto, int Value)[] Coins =
    [
        ("CECoinCopper1", 1),
        ("CECoinSilver1", 10),
        ("CECoinGold1", 100),
        ("CECoinPlatinum1", 1000),
    ];

    private readonly List<int> _freeSlots = new();
    private readonly List<EntityUid> _offers = new();

    /// <summary>
    /// Base value of one entity of the prototype.
    /// </summary>
    public virtual double EstimatePrice(EntProtoId proto)
    {
        return Proto.TryIndex(proto, out var indexed) ? _economy.GetEstimatedPrice(indexed) : 0;
    }

    /// <summary>
    /// Slots a new offer can be put into: empty and, on discount tables, not sold from tonight.
    /// </summary>
    public void GetFreeSlots(Entity<CETradeTableComponent> table, List<int> result)
    {
        result.Clear();
        _discountQuery.TryComp(table, out var discount);
        for (var i = 0; i < table.Comp.Slots.Count; i++)
        {
            if (discount == null || !discount.SoldSlots.Contains(i))
                result.Add(i);
        }

        var children = Transform(table).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (_offerQuery.TryComp(child, out var offer))
                result.Remove(offer.Slot);
        }
    }

    public bool HasOffer(EntityUid table)
    {
        var children = Transform(table).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (_offerQuery.HasComp(child))
                return true;
        }

        return false;
    }

    public bool HasFreeSlot(Entity<CETradeTableComponent> table)
    {
        GetFreeSlots(table, _freeSlots);
        return _freeSlots.Count > 0;
    }

    /// <summary>
    /// Spawns an offer into a random empty slot and lets the table's stock source fill it
    /// (see <see cref="CETradeTableFillOfferEvent"/>).
    /// </summary>
    public bool TryRestock(Entity<CETradeTableComponent> table)
    {
        GetFreeSlots(table, _freeSlots);
        if (_freeSlots.Count == 0)
            return false;

        var slot = _random.Pick(_freeSlots);
        var position = table.Comp.Slots[slot] + _random.NextVector2(table.Comp.SlotJitter);
        var uid = SpawnAttachedTo(table.Comp.OfferEntity, new EntityCoordinates(table, position));

        var comp = EnsureComp<CETradeOfferComponent>(uid);
        comp.Slot = slot;

        var ev = new CETradeTableFillOfferEvent(uid);
        RaiseLocalEvent(table, ref ev);

        if (!ev.Handled)
        {
            Del(uid);
            return false;
        }

        return true;
    }

    /// <summary>
    /// Writes the whole exchange into a freshly spawned offer.
    /// </summary>
    /// <param name="name">Offer name; defaults to the first reward's or cost's name.</param>
    /// <param name="guides">Guidebook pages the offer links to.</param>
    public void FillOffer(EntityUid uid,
        List<CEResourceRequirement> cost,
        List<CETradeReward> reward,
        int payPrice,
        int receivePrice,
        EntProtoId? preview = null,
        string? name = null,
        List<ProtoId<GuideEntryPrototype>>? guides = null)
    {
        if (!_offerQuery.TryComp(uid, out var comp))
            return;

        comp.Cost = new List<CEResourceRequirement>(cost);
        comp.Reward = new List<CETradeReward>(reward);
        comp.PayPrice = payPrice;
        comp.ReceivePrice = receivePrice;
        comp.Preview = preview;
        comp.Guides = guides is null ? new() : new List<ProtoId<GuideEntryPrototype>>(guides);
        Dirty(uid, comp);

        _meta.SetEntityName(uid, name ?? GetOfferName(comp.Reward, comp.Cost) ?? string.Empty);
        if (comp.Reward.Count > 0 && GetPreview(comp) is { } previewId && Proto.TryIndex(previewId, out var previewProto))
            _meta.SetEntityDescription(uid, previewProto.Description);
    }

    [SubscribeLocalEvent]
    private void OnDiscountTableFill(Entity<CETradeDiscountTableComponent> ent, ref CETradeTableFillOfferEvent args)
    {
        if (args.Handled)
            return;

        if (PickDiscountOffer(ent) is not { } offer)
            return;

        var (pay, receive) = GetPrices(offer, ent.Comp.PriceMultiplier);
        FillOffer(args.Offer,
            offer.Cost,
            offer.Reward,
            pay,
            receive,
            offer.Preview,
            GetOfferName(offer));

        args.Handled = true;
    }

    /// <summary>
    /// Keeps a discount table from restocking the offer's slot until the next night.
    /// </summary>
    protected void MarkSlotSold(Entity<CETradeOfferComponent> offer)
    {
        if (_discountQuery.TryComp(Transform(offer).ParentUid, out var discount))
            discount.SoldSlots.Add(offer.Comp.Slot);
    }

    protected void ResetSoldSlots(EntityUid map)
    {
        var query = EntityQueryEnumerator<CETradeDiscountTableComponent, TransformComponent>();
        while (query.MoveNext(out _, out var discount, out var xform))
        {
            if (xform.MapUid == map)
                discount.SoldSlots.Clear();
        }
    }

    /// <summary>
    /// Removes a random offer from the table.
    /// </summary>
    public bool TryClearOne(Entity<CETradeTableComponent> table)
    {
        _offers.Clear();
        var children = Transform(table).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (_offerQuery.HasComp(child))
                _offers.Add(child);
        }

        if (_offers.Count == 0)
            return false;

        QueueDel(_random.Pick(_offers));
        return true;
    }

    /// <summary>
    /// A random purchase of the table's lists: no orders and no barter. Offer chance and stock don't matter here.
    /// </summary>
    private CETradeOfferPrototype? PickDiscountOffer(Entity<CETradeDiscountTableComponent> table)
    {
        var pool = new List<CETradeOfferPrototype>();
        foreach (var offer in Proto.EnumeratePrototypes<CETradeOfferPrototype>())
        {
            if (offer.Reward.Count > 0 && offer.Cost.Count == 0 && table.Comp.Lists.Contains(offer.List))
                pool.Add(offer);
        }

        return pool.Count > 0 ? _random.Pick(pool) : null;
    }

    /// <summary>
    /// Unrounded value of one deal: coins the player pays and receives. At most one of the two is non-zero,
    /// see <see cref="CETradeOfferPrototype"/>. Turn it into coins with <see cref="GetTotal"/>.
    /// </summary>
    public (double Pay, double Receive) GetUnitPrices(CETradeOfferPrototype offer, float multiplier = 1f)
    {
        var sells = offer.Reward.Count > 0;
        if (sells == offer.Cost.Count > 0)
            return (0, 0);

        double price = offer.Bonus;
        foreach (var reward in offer.Reward)
        {
            price += reward.GetPrice(EntityManager);
        }

        foreach (var cost in offer.Cost)
        {
            price += cost.GetPrice(EntityManager, Proto);
        }

        var unit = price * multiplier;
        // Even a worthless offer costs a coin.
        if (unit <= 0)
            unit = 1;

        return sells ? (unit, 0) : (0, unit);
    }

    /// <summary>
    /// Coins for one deal of the offer.
    /// </summary>
    public (int Pay, int Receive) GetPrices(CETradeOfferPrototype offer, float multiplier = 1f)
    {
        var (pay, receive) = GetUnitPrices(offer, multiplier);
        return (GetTotal(pay, 1), GetTotal(receive, 1));
    }

    /// <summary>
    /// Coins for <paramref name="count"/> deals at once. Rounded after multiplying, so cheap goods
    /// bought in bulk don't cost a whole coin each.
    /// </summary>
    public static int GetTotal(double unit, int count)
    {
        if (unit <= 0 || count <= 0)
            return 0;

        return Math.Max(1, (int) Math.Round(unit * count, MidpointRounding.AwayFromZero));
    }

    /// <summary>
    /// The most deals, up to <paramref name="max"/>, that <paramref name="coins"/> pay for.
    /// </summary>
    public static int GetAffordableCount(double unit, int coins, int max)
    {
        while (max > 0 && GetTotal(unit, max) > coins)
        {
            max--;
        }

        return max;
    }

    /// <summary>
    /// Items the user can trade away: held items, pocket items and the contents of any carried storage.
    /// Worn equipment itself is never included.
    /// </summary>
    public HashSet<EntityUid> CollectTradeableItems(EntityUid user)
    {
        var result = new HashSet<EntityUid>();

        foreach (var held in _hands.EnumerateHeld(user))
        {
            AddWithContents(held, result, true);
        }

        if (_inventory.TryGetContainerSlotEnumerator(user, out var slots))
        {
            while (slots.NextItem(out var item, out var slot))
            {
                AddWithContents(item, result, (slot.SlotFlags & SlotFlags.POCKET) != 0);
            }
        }

        return result;
    }

    private void AddWithContents(EntityUid uid, HashSet<EntityUid> result, bool includeSelf)
    {
        if (includeSelf)
            result.Add(uid);

        if (!_storageQuery.TryComp(uid, out var storage))
            return;

        foreach (var contained in storage.Container.ContainedEntities)
        {
            AddWithContents(contained, result, true);
        }
    }

    public EntProtoId? GetPreview(CETradeOfferPrototype offer, int receivePrice)
    {
        return GetPreview(offer.Preview, offer.Reward, offer.Cost, receivePrice, out _);
    }

    public EntProtoId? GetPreview(CETradeOfferComponent offer)
    {
        return GetPreview(offer, out _);
    }

    /// <param name="stackCount">Stack size to display, or null to keep the prototype's own.</param>
    public EntProtoId? GetPreview(CETradeOfferComponent offer, out int? stackCount)
    {
        return GetPreview(offer.Preview, offer.Reward, offer.Cost, offer.ReceivePrice, out stackCount);
    }

    /// <summary>
    /// Entity whose sprite represents the offer: explicit preview, first reward, coins when paying out, first cost.
    /// </summary>
    private EntProtoId? GetPreview(EntProtoId? preview,
        List<CETradeReward> rewards,
        List<CEResourceRequirement> costs,
        int receivePrice,
        out int? stackCount)
    {
        stackCount = null;

        if (preview is { } explicitPreview)
            return explicitPreview;

        foreach (var reward in rewards)
        {
            if (reward.GetPreview() is { } rewardPreview)
                return rewardPreview;
        }

        if (receivePrice > 0)
        {
            var coin = GetCoinPreview(receivePrice, out var count);
            stackCount = count;
            return coin;
        }

        foreach (var cost in costs)
        {
            foreach (var layer in cost.GetRequirementIcon(EntityManager, Proto))
            {
                if (layer.Entity is { } entity)
                    return entity;
            }
        }

        return null;
    }

    /// <summary>
    /// The biggest coin denomination not exceeding the amount, and how many of those coins fit into it.
    /// </summary>
    public static EntProtoId GetCoinPreview(int amount, out int count)
    {
        for (var i = Coins.Length - 1; i >= 0; i--)
        {
            if (Coins[i].Value > amount && i > 0)
                continue;

            count = Math.Max(1, amount / Coins[i].Value);
            return Coins[i].Proto;
        }

        count = 1;
        return Coins[0].Proto;
    }

    public string GetOfferName(CETradeOfferPrototype offer)
    {
        if (offer.Name is { } name)
            return Loc.GetString(name);

        return GetOfferName(offer.Reward, offer.Cost) ?? offer.ID;
    }

    private string? GetOfferName(List<CETradeReward> rewards, List<CEResourceRequirement> costs)
    {
        foreach (var reward in rewards)
        {
            return reward.GetName(Proto);
        }

        foreach (var cost in costs)
        {
            return cost.GetRequirementTitle(Proto);
        }

        return null;
    }

    [SubscribeLocalEvent]
    private void OnOfferExamined(Entity<CETradeOfferComponent> ent, ref ExaminedEvent args)
    {
        var offer = ent.Comp;

        using (args.PushGroup(nameof(CETradeOfferComponent)))
        {
            if (offer.Cost.Count > 0 || ent.Comp.PayPrice > 0)
            {
                args.PushMarkup(Loc.GetString("ce-trade-examine-cost"));
                foreach (var cost in offer.Cost)
                {
                    args.PushMarkup(Loc.GetString("ce-trade-examine-entry", ("name", cost.GetRequirementTitle(Proto))));
                }

                if (ent.Comp.PayPrice > 0)
                    args.PushMarkup(Loc.GetString("ce-trade-examine-entry", ("name", Currency.GetCurrencyPrettyString(ent.Comp.PayPrice))));
            }

            if (offer.Reward.Count > 0 || ent.Comp.ReceivePrice > 0)
            {
                args.PushMarkup(Loc.GetString("ce-trade-examine-reward"));
                foreach (var reward in offer.Reward)
                {
                    args.PushMarkup(Loc.GetString("ce-trade-examine-entry", ("name", reward.GetName(Proto))));
                }

                if (ent.Comp.ReceivePrice > 0)
                    args.PushMarkup(Loc.GetString("ce-trade-examine-entry", ("name", Currency.GetCurrencyPrettyString(ent.Comp.ReceivePrice))));
            }
        }
    }
}

/// <summary>
/// Broadcast after a player completes an exchange with a trade offer.
/// </summary>
[ByRefEvent]
public readonly record struct CETradeCompletedEvent(
    EntityUid Buyer,
    EntityUid Offer,
    int Paid,
    int Received);
