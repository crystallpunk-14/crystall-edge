using System.Numerics;
using Content.Client.UserInterface.Controls;
using Content.Shared._CE.LockKey.Components;
using Content.Shared.Lock;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Timing;

namespace Content.Client._CE.LockKey.UI;

/// <summary>
/// The keypad of a code lock: opens a locked one, changes the code and locks an unlocked one.
/// </summary>
public sealed class CECodeLockWindow : FancyWindow
{
    private readonly IEntityManager _entity;

    public readonly CECodeLockControl Keypad = new();
    public readonly Button LockButton = new();

    private EntityUid _owner;

    public CECodeLockWindow()
    {
        _entity = IoCManager.Resolve<IEntityManager>();
        MinSize = new Vector2(260, 160);

        var box = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 8,
            Margin = new Thickness(10),
        };
        LockButton.Text = Loc.GetString("ce-code-lock-lock");
        box.AddChild(Keypad);
        box.AddChild(LockButton);
        ContentsContainer.AddChild(box);
    }

    public void SetLock(EntityUid owner)
    {
        _owner = owner;
        Update();
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        Update();
    }

    private void Update()
    {
        if (!_entity.TryGetComponent<CECodeLockComponent>(_owner, out var codeLock)
            || !_entity.TryGetComponent<CELockComponent>(_owner, out var ceLock)
            || !_entity.TryGetComponent<LockComponent>(_owner, out var lockComp))
            return;

        Keypad.SetCode(codeLock.Length, lockComp.Locked ? null : ceLock.Shape);
        LockButton.Visible = !lockComp.Locked;
    }
}
