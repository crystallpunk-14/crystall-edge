using Content.Shared._CE.Mail;
using Content.Shared.Hands.EntitySystems;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Shared.Audio.Systems;

namespace Content.Client._CE.Mail;

public sealed partial class CEMailboxBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [Dependency] private IPlayerManager _player = default!;

    private CEMailboxWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<CEMailboxWindow>();
        _window.Title = EntMan.GetComponent<MetaDataComponent>(Owner).EntityName;

        // The parcel is whatever the player used on the mailbox to open this window.
        if (_player.LocalEntity is { } user &&
            EntMan.System<SharedHandsSystem>().GetActiveItem(user) is { } item)
        {
            _window.SetParcel(item);
        }

        _window.OnSend += Send;
    }

    private void Send(EntityUid item, uint recordId)
    {
        SendMessage(new CEMailboxSendMessage(EntMan.GetNetEntity(item), recordId));

        // The sender hears their own client, the server plays it for everyone else.
        if (EntMan.TryGetComponent<CEMailboxComponent>(Owner, out var mailbox))
        {
            EntMan.System<SharedAudioSystem>()
                .PlayPredicted(mailbox.SendSound, Owner, _player.LocalEntity);
        }

        // One press, one parcel: a second press before the server answers would repeat the sound.
        Close();
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is CEMailboxUiState cast)
            _window?.UpdateState(cast);
    }
}
