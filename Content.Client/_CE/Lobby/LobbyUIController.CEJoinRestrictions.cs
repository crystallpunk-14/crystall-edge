using Content.Client._CE.JoinRestrictions;
using Robust.Client.UserInterface.Controllers;

// Partial of the upstream class, so the namespace has to match it.
namespace Content.Client.Lobby;

public sealed partial class LobbyUIController : IOnSystemChanged<CEJoinRestrictionSystem>
{
    public void OnSystemLoaded(CEJoinRestrictionSystem system)
    {
        system.Updated += CERefreshJoinRestrictions;
    }

    public void OnSystemUnloaded(CEJoinRestrictionSystem system)
    {
        system.Updated -= CERefreshJoinRestrictions;
    }

    private void CERefreshJoinRestrictions()
    {
        _characterSetup?.ReloadCharacterPickers();
        (_stateManager.CurrentState as LobbyState)?.CEUpdateJoinRefusals();
    }
}
