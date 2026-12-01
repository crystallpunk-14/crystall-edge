using Content.Shared._CE.Chancery;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;

namespace Content.Client._CE.Chancery;

public sealed partial class CEAccountingDeskBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private CEAccountingDeskWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<CEAccountingDeskWindow>();
        _window.Title = EntMan.GetComponent<MetaDataComponent>(Owner).EntityName;
        _window.Setup(Owner);
        _window.OnPick += form => SendMessage(new CEAccountingDeskPickFormMessage(form));
        _window.OnSetField += (key, value) => SendMessage(new CEAccountingDeskSetFieldMessage(key, value));
        _window.OnSend += () => SendMessage(new CEAccountingDeskSendMessage());
        _window.OnReset += () => SendMessage(new CEAccountingDeskResetMessage());
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is CEAccountingDeskUiState desk)
            _window?.SetState(desk);
    }
}
