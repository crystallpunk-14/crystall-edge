using Content.Client.UserInterface.Controls;
using Robust.Shared.Input;

namespace Content.Client._CE.UserInterface.Controls;

/// <summary>
/// An item slot of a window, looking like an inventory pocket. Shows the entity given to
/// <see cref="SlotControl.SetEntity"/> and raises <see cref="OnClicked"/>; moving items is up to the window.
/// </summary>
public sealed class CEItemSlotControl : SlotControl
{
    public event Action? OnClicked;

    public CEItemSlotControl()
    {
        ButtonTexturePath = "Slots/pocket";
        FullButtonTexturePath = "template_small";

        ButtonRect.OnMouseEntered += _ => Highlight = true;
        ButtonRect.OnMouseExited += _ => Highlight = false;

        Pressed += (args, _) =>
        {
            if (args.Function != EngineKeyFunctions.UIClick)
                return;

            args.Handle();
            OnClicked?.Invoke();
        };
    }
}
