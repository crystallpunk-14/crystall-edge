using Content.Shared._CE.Deduction;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._CE.Deduction;

[UsedImplicitly]
public sealed class CEDeductionBoardBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private CEDeductionBoardWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<CEDeductionBoardWindow>();
        _window.OnMark += (resident, role, mark) => SendMessage(new CEDeductionBoardMarkMessage(resident, role, mark));
        SendMessage(new CEDeductionBoardRequestMessage());
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);

        if (message is CEDeductionBoardDataMessage data)
            _window?.SetData(data);
    }
}
