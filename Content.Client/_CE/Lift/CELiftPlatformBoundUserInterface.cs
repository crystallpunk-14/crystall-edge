using Content.Client.UserInterface.Controls;
using Content.Shared._CE.Lift;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Shared.Utility;

namespace Content.Client._CE.Lift;

/// <summary>
/// The floor menu of a lift platform: a radial menu with a button for every other floor the platform can ride to.
/// </summary>
[UsedImplicitly]
public sealed partial class CELiftPlatformBoundUserInterface : BoundUserInterface
{
    private static readonly ResPath Icons = new("/Textures/_CE/Actions/misc.rsi");

    private SimpleRadialMenu? _menu;

    public CELiftPlatformBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _menu = this.CreateWindow<SimpleRadialMenu>();
        _menu.Track(Owner);
        _menu.OpenOverMouseScreenPosition();
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is not CELiftPlatformBuiState liftState || _menu == null)
            return;

        var options = new List<RadialMenuOptionBase>();

        // Highest floor first.
        for (var i = liftState.Stops.Count - 1; i >= 0; i--)
        {
            var stop = liftState.Stops[i];
            if (stop == liftState.Level)
                continue;

            var offset = stop - liftState.Level;
            var tooltip = Loc.GetString(offset > 0 ? "ce-lift-stop-up" : "ce-lift-stop-down", ("count", Math.Abs(offset)));
            if (stop == liftState.Home)
                tooltip = Loc.GetString("ce-lift-stop-home", ("stop", tooltip));

            options.Add(new RadialMenuActionOption<int>(Ride, stop)
            {
                ToolTip = tooltip,
                IconSpecifier = RadialMenuIconSpecifier.With(new SpriteSpecifier.Rsi(Icons, offset > 0 ? "up" : "down")),
            });
        }

        // Nowhere to ride: the menu has nothing to offer.
        if (options.Count == 0)
        {
            Close();
            return;
        }

        _menu.SetButtons(options);
    }

    private void Ride(int level)
    {
        SendMessage(new CELiftRideMessage(level));
    }
}
