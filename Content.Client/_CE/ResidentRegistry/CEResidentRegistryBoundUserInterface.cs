using Content.Client.CrewManifest;
using Content.Shared.CartridgeLoader.Cartridges;
using Robust.Client.UserInterface;

namespace Content.Client._CE.ResidentRegistry;

public sealed class CEResidentRegistryBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private CrewManifestUi? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<CrewManifestUi>();
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is CrewManifestUiState cast)
            _window?.Populate(cast.StationName, cast.Entries);
    }
}
