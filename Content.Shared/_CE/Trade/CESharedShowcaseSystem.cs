using Content.Shared._CE.Trade.Components;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Item;
using Content.Shared.Lock;
using Content.Shared.Popups;
using Robust.Shared.Containers;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared._CE.Trade;

public abstract partial class CESharedShowcaseSystem : EntitySystem
{
    [Dependency] protected LockSystem Lock = default!;
    [Dependency] protected SharedContainerSystem Container = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    [Dependency] private EntityQuery<ItemComponent> _itemQuery = default!;

    public const int MaxPrice = 1_000_000;

    public static string GetSlotId(int slot) => $"ce-showcase-{slot}";

    public EntityUid? GetItem(EntityUid showcase, int slot)
    {
        return Container.TryGetContainer(showcase, GetSlotId(slot), out var container) && container.ContainedEntities.Count > 0
            ? container.ContainedEntities[0]
            : null;
    }

    [SubscribeLocalEvent]
    private void OnInit(Entity<CEShowcaseComponent> ent, ref ComponentInit args)
    {
        for (var i = 0; i < ent.Comp.Slots.Count; i++)
        {
            Container.EnsureContainer<ContainerSlot>(ent, GetSlotId(i));
            if (ent.Comp.Prices.Count <= i)
                ent.Comp.Prices.Add(0);
        }
    }

    [SubscribeLocalEvent]
    private void OnActivate(Entity<CEShowcaseComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex || Lock.IsLocked(ent.Owner))
            return;

        args.Handled = true;
        _ui.OpenUi(ent.Owner, CEShowcaseUiKey.Key, args.User, predicted: true);
    }

    // After the held item had its say, so that keys and tools keep working.
    [SubscribeLocalEvent]
    private void OnAfterInteractUsing(Entity<CEShowcaseComponent> ent, ref AfterInteractUsingEvent args)
    {
        if (args.Handled || !args.CanReach || Lock.IsLocked(ent.Owner))
            return;

        args.Handled = true;
        _ui.OpenUi(ent.Owner, CEShowcaseUiKey.Key, args.User, predicted: true);
    }

    [SubscribeLocalEvent]
    private void OnLockAttempt(Entity<CEShowcaseComponent> ent, ref LockToggleAttemptEvent args)
    {
        if (args.Cancelled || Lock.IsLocked(ent.Owner) || Transform(ent).Anchored)
            return;

        args.Cancelled = true;
        if (!args.Silent)
            _popup.PopupClient(Loc.GetString("ce-showcase-not-anchored"), ent, args.User);
    }

    [SubscribeLocalEvent]
    private void OnLockToggled(Entity<CEShowcaseComponent> ent, ref LockToggledEvent args)
    {
        if (args.Locked)
            _ui.CloseUi(ent.Owner, CEShowcaseUiKey.Key);

        LockChanged(ent);
    }

    protected virtual void LockChanged(Entity<CEShowcaseComponent> ent)
    {
    }

    // Takes the item of the slot out, or puts the held item into an empty one.
    [SubscribeLocalEvent]
    private void OnSlotMessage(Entity<CEShowcaseComponent> ent, ref CEShowcaseSlotMessage args)
    {
        if (Lock.IsLocked(ent.Owner) || !IsValidSlot(ent, args.Slot))
            return;

        if (!Container.TryGetContainer(ent, GetSlotId(args.Slot), out var container))
            return;

        if (GetItem(ent, args.Slot) is { } item)
        {
            if (!Container.Remove(item, container))
                return;

            _hands.PickupOrDrop(args.Actor, item);
        }
        else
        {
            if (_hands.GetActiveItem(args.Actor) is not { } held
                || !_itemQuery.HasComp(held)
                || !_hands.TryDropIntoContainer(args.Actor, held, container))
                return;
        }

        SetPrice(ent, args.Slot, 0);
    }

    [SubscribeLocalEvent]
    private void OnPriceMessage(Entity<CEShowcaseComponent> ent, ref CEShowcasePriceMessage args)
    {
        if (Lock.IsLocked(ent.Owner) || !IsValidSlot(ent, args.Slot))
            return;

        SetPrice(ent, args.Slot, Math.Clamp(args.Price, 0, MaxPrice));
    }

    protected static bool IsValidSlot(Entity<CEShowcaseComponent> ent, int slot)
    {
        return slot >= 0 && slot < ent.Comp.Slots.Count && slot < ent.Comp.Prices.Count;
    }

    private void SetPrice(Entity<CEShowcaseComponent> ent, int slot, int price)
    {
        ent.Comp.Prices[slot] = price;
        Dirty(ent);
    }

    protected void SetDisplay(Entity<CEShowcaseDisplayComponent> display, EntityUid item, int slot, int price)
    {
        display.Comp.Item = item;
        display.Comp.Slot = slot;
        display.Comp.Price = price;
        Dirty(display);
    }

    // The buyer inspects the very item they would get.
    [SubscribeLocalEvent]
    private void OnDisplayExamined(Entity<CEShowcaseDisplayComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.Item is not { } item || TerminatingOrDeleted(item))
            return;

        var ev = new ExaminedEvent(new FormattedMessage(),
            item,
            args.Examiner,
            args.IsInDetailsRange,
            !string.IsNullOrEmpty(MetaData(item).EntityDescription));
        RaiseLocalEvent(item, ev);

        var message = ev.GetTotalMessage();
        if (!message.IsEmpty)
            args.PushMessage(message);
    }
}

[Serializable, NetSerializable]
public enum CEShowcaseUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class CEShowcaseSlotMessage(int slot) : BoundUserInterfaceMessage
{
    public readonly int Slot = slot;
}

[Serializable, NetSerializable]
public sealed class CEShowcasePriceMessage(int slot, int price) : BoundUserInterfaceMessage
{
    public readonly int Slot = slot;
    public readonly int Price = price;
}

[Serializable, NetSerializable]
public sealed class CEShowcaseWithdrawMessage : BoundUserInterfaceMessage;
