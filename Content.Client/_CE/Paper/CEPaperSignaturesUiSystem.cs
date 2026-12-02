using Content.Client.Paper.UI;
using Content.Shared._CE.Paper;
using Content.Shared.Paper;
using Robust.Client.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Client._CE.Paper;

/// <summary>
/// Redraws the signatures of an opened paper when a new one arrives from the server.
/// </summary>
public sealed partial class CEPaperSignaturesUiSystem : EntitySystem
{
    [Dependency] private UserInterfaceSystem _ui = default!;

    [SubscribeLocalEvent]
    private void OnHandleState(Entity<CEPaperSignaturesComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (_ui.TryGetOpenUi<PaperBoundUserInterface>(ent.Owner, PaperComponent.PaperUiKey.Key, out var bui))
            bui.RefreshSignatures();
    }
}
