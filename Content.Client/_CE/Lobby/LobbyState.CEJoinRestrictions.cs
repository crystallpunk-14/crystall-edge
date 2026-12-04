using Content.Client._CE.JoinRestrictions;
using Content.Shared.Preferences;
using Robust.Shared.Player;
using Robust.Shared.Utility;

// Partial of the upstream class, so the namespace has to match it.
namespace Content.Client.Lobby;

public sealed partial class LobbyState
{
    [Dependency] private IClientPreferencesManager _cePreferences = default!;
    [Dependency] private ISharedPlayerManager _cePlayer = default!;

    /// <summary>
    /// Greys out the join / ready button and lists why the selected character can't join.
    /// </summary>
    public void CEUpdateJoinRefusals()
    {
        if (Lobby == null)
            return;

        var message = new FormattedMessage();
        if (_cePlayer.LocalSession is { } session
            && _cePreferences.Preferences is { } preferences
            && preferences.SelectedCharacter is HumanoidCharacterProfile profile)
        {
            var restrictions = _entityManager.System<CEJoinRestrictionSystem>();
            foreach (var refusal in restrictions.GetRefusals(session, profile, preferences.SelectedCharacterIndex))
            {
                if (!message.IsEmpty)
                    message.PushNewline();

                message.AddMessage(refusal.Message);
            }
        }

        var refused = !message.IsEmpty;
        Lobby.CEJoinRefusals.SetMessage(message);
        Lobby.CEJoinRefusals.Visible = refused;

        // A player who is already ready must still be able to unready.
        Lobby.ReadyButton.Disabled = _gameTicker.IsGameStarted
            ? _gameTicker.DisallowedLateJoin || refused
            : refused && !Lobby.ReadyButton.Pressed;
    }
}
