using Content.Shared._CE.LockKey;
using Content.Shared._CE.Trade;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._CE.Trade;

[UsedImplicitly]
public sealed class CEShowcaseBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private CEShowcaseWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<CEShowcaseWindow>();
        _window.Title = EntMan.GetComponent<MetaDataComponent>(Owner).EntityName;
        _window.OnSlotPressed += slot => SendPredictedMessage(new CEShowcaseSlotMessage(slot));
        _window.OnPriceChanged += (slot, price) => SendPredictedMessage(new CEShowcasePriceMessage(slot, price));
        _window.Keypad.OnCodeEntered += code => SendPredictedMessage(new CECodeLockSetMessage(code));
        _window.LockButton.OnPressed += _ => SendPredictedMessage(new CECodeLockLockMessage());
        _window.WithdrawButton.OnPressed += _ => SendMessage(new CEShowcaseWithdrawMessage());
        _window.SetShowcase(Owner);
    }
}
