using Content.Client.Eui;
using Content.Shared._CE.Confirm;
using Content.Shared.Eui;
using JetBrains.Annotations;

namespace Content.Client._CE.Confirm;

[UsedImplicitly]
public sealed class CEConfirmEui : BaseEui
{
    private readonly CEConfirmWindow _window = new();
    private bool _answered;

    public CEConfirmEui()
    {
        _window.AcceptButton.OnPressed += _ => Answer(true);
        _window.DenyButton.OnPressed += _ => Answer(false);
        _window.OnClose += () => Answer(false);
    }

    public override void Opened()
    {
        _window.OpenCentered();
    }

    public override void HandleState(EuiStateBase state)
    {
        if (state is not CEConfirmEuiState confirm)
            return;

        _window.Title = Loc.GetString(confirm.Title);
        _window.Message.SetMessage(Loc.GetString(confirm.Text));
    }

    public override void Closed()
    {
        _answered = true;
        _window.Close();
    }

    private void Answer(bool accepted)
    {
        if (_answered)
            return;

        _answered = true;
        SendMessage(new CEConfirmChoiceMessage(accepted));
        _window.Close();
    }
}
