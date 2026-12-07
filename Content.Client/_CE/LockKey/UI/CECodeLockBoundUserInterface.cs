using Content.Shared._CE.LockKey;
using Content.Shared.Lock;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._CE.LockKey.UI;

[UsedImplicitly]
public sealed class CECodeLockBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private CECodeLockWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<CECodeLockWindow>();
        _window.Title = EntMan.GetComponent<MetaDataComponent>(Owner).EntityName;
        _window.SetLock(Owner);
        _window.Keypad.OnCodeEntered += code =>
        {
            if (EntMan.GetComponent<LockComponent>(Owner).Locked)
                SendPredictedMessage(new CECodeLockEnterMessage(code));
            else
                SendPredictedMessage(new CECodeLockSetMessage(code));
        };
        _window.LockButton.OnPressed += _ => SendPredictedMessage(new CECodeLockLockMessage());
    }
}
