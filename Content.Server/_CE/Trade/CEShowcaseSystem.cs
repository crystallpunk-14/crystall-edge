using System.Linq;
using Content.Server._CE.Currency;
using Content.Shared._CE.Trade;
using Content.Shared._CE.Trade.Components;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.Destructible;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Utility;

namespace Content.Server._CE.Trade;

public sealed partial class CEShowcaseSystem : CESharedShowcaseSystem
{
    [Dependency] private CECurrencySystem _currency = default!;
    [Dependency] private CETradeSystem _trade = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private MetaDataSystem _meta = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;

    [Dependency] private EntityQuery<CEShowcaseDisplayComponent> _displayQuery = default!;
    [Dependency] private EntityQuery<CEShowcaseComponent> _showcaseQuery = default!;

    protected override void LockChanged(Entity<CEShowcaseComponent> ent)
    {
        RefreshDisplays(ent);
    }

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<CEShowcaseComponent> ent, ref MapInitEvent args)
    {
        RefreshDisplays(ent);
    }

    // An item can leave a locked showcase on its own, e.g. by being sold or rotting away.
    [SubscribeLocalEvent]
    private void OnItemRemoved(Entity<CEShowcaseComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (!TerminatingOrDeleted(ent) && Lock.IsLocked(ent.Owner))
            RefreshDisplays(ent);
    }

    [SubscribeLocalEvent]
    private void OnDisplayInteract(Entity<CEShowcaseDisplayComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        TryBuy(ent, args.User);
    }

    /// <summary>
    /// Takes the price from the user into the showcase and gives them the item.
    /// </summary>
    public bool TryBuy(Entity<CEShowcaseDisplayComponent> display, EntityUid user)
    {
        var showcase = Transform(display).ParentUid;
        if (!_showcaseQuery.TryComp(showcase, out var comp) || !Lock.IsLocked(showcase))
            return false;

        var slot = display.Comp.Slot;
        if (!IsValidSlot((showcase, comp), slot)
            || display.Comp.Item is not { } item
            || GetItem(showcase, slot) != item
            || !Container.TryGetContainer(showcase, GetSlotId(slot), out var container))
            return false;

        var price = comp.Prices[slot];
        if (!_currency.TryTakeCurrency(user, price, out var change))
        {
            var missing = FormattedMessage.RemoveMarkupPermissive(_currency.GetCurrencyPrettyString(price)).Trim();
            _popup.PopupEntity(Loc.GetString("ce-trade-missing", ("items", missing)), showcase, user, PopupType.SmallCaution);
            return false;
        }

        comp.Money += price;
        comp.Prices[slot] = 0;
        Dirty(showcase, comp);

        Container.Remove(item, container, force: true);

        // Logged before delivery: a stack may merge into the buyer's and stop existing.
        _adminLog.Add(LogType.StorePurchase,
            LogImpact.Low,
            $"{ToPrettyString(user):player} bought {ToPrettyString(item):entity} for {price} coins from {ToPrettyString(showcase):entity}");

        _audio.PlayPvs(comp.TradeSound, showcase);
        var position = _transform.GetMapCoordinates(showcase);
        var coords = Transform(showcase).Coordinates;
        _trade.Deliver(new List<EntityUid> { item }, user, position, coords, handsFirst: true);

        if (change > 0)
            GiveMoney(change, user, position, coords);

        return true;
    }

    [SubscribeLocalEvent]
    private void OnWithdraw(Entity<CEShowcaseComponent> ent, ref CEShowcaseWithdrawMessage args)
    {
        if (Lock.IsLocked(ent.Owner) || ent.Comp.Money <= 0)
            return;

        var money = ent.Comp.Money;
        ent.Comp.Money = 0;
        Dirty(ent);

        // Coins handed over by the server are silent to the one who gets them.
        _audio.PlayPvs(ent.Comp.WithdrawSound, ent);
        GiveMoney(money, args.Actor, _transform.GetMapCoordinates(ent), Transform(ent).Coordinates, handsFirst: true);
    }

    [SubscribeLocalEvent]
    private void OnDestruction(Entity<CEShowcaseComponent> ent, ref DestructionEventArgs args)
    {
        var coords = Transform(ent).Coordinates;
        for (var i = 0; i < ent.Comp.Slots.Count; i++)
        {
            if (GetItem(ent, i) is not { } item || !Container.TryGetContainer(ent, GetSlotId(i), out var container))
                continue;

            Container.Remove(item, container, force: true, destination: coords);
        }

        if (ent.Comp.Money > 0)
            _currency.GenerateMoney(ent.Comp.Money, coords);

        ent.Comp.Money = 0;
    }

    private void GiveMoney(int amount, EntityUid user, MapCoordinates position, EntityCoordinates coords, bool handsFirst = false)
    {
        var coins = _currency.GenerateMoney(amount, _transform.ToCoordinates(position)).ToList();
        _trade.Deliver(coins, user, position, coords, handsFirst);
    }

    // Goods are shown only while the showcase is locked.
    private void RefreshDisplays(Entity<CEShowcaseComponent> ent)
    {
        var old = new List<EntityUid>();
        var children = Transform(ent).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (_displayQuery.HasComp(child))
                old.Add(child);
        }

        foreach (var display in old)
        {
            QueueDel(display);
        }

        if (!Lock.IsLocked(ent.Owner))
            return;

        // The slots keep their places on screen however the showcase was turned.
        var rotation = -Transform(ent).LocalRotation;
        for (var i = 0; i < ent.Comp.Slots.Count; i++)
        {
            if (GetItem(ent, i) is not { } item)
                continue;

            var uid = SpawnAttachedTo(ent.Comp.DisplayEntity,
                new EntityCoordinates(ent, rotation.RotateVec(ent.Comp.Slots[i])));
            var display = EnsureComp<CEShowcaseDisplayComponent>(uid);
            SetDisplay((uid, display), item, i, ent.Comp.Prices[i]);

            _meta.SetEntityName(uid, Name(item));
            _meta.SetEntityDescription(uid, MetaData(item).EntityDescription);
        }
    }
}
