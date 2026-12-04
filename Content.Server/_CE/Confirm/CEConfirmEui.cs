using Content.Server.EUI;
using Content.Shared._CE.Confirm;
using Content.Shared.Eui;

namespace Content.Server._CE.Confirm;

/// <summary>
/// A generic "are you sure" window. The action has to check by itself that it still makes sense.
/// </summary>
public sealed class CEConfirmEui(LocId title, LocId text, Action onAccept) : BaseEui
{
    public override void Opened()
    {
        base.Opened();
        StateDirty();
    }

    public override EuiStateBase GetNewState()
    {
        return new CEConfirmEuiState(title, text);
    }

    public override void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);

        if (msg is not CEConfirmChoiceMessage choice)
            return;

        Close();

        if (choice.Accepted)
            onAccept();
    }
}
