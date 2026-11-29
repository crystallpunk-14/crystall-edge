using Content.Client._CE.Breath;
using Content.Client._CE.UserInterface.Screens;
using Content.Client._CE.UserInterface.Systems.Vitals.Widgets;
using Content.Client.Gameplay;
using Content.Client.UserInterface.Screens;
using Content.Client.UserInterface.Systems.Gameplay;
using Content.Shared._CE.Breath;
using JetBrains.Annotations;
using Robust.Client.Player;
using Robust.Client.UserInterface.Controllers;
using Robust.Shared.Timing;

namespace Content.Client._CE.UserInterface.Systems.Vitals;

/// <summary>
/// Shows the air bar while the local mob is under water or still catching its breath.
/// </summary>
[UsedImplicitly]
public sealed partial class CEBreathUiController : UIController,
    IOnStateEntered<GameplayState>,
    IOnStateExited<GameplayState>
{
    [Dependency] private IPlayerManager _player = default!;

    private CEClientBreathSystem? _breathSystem;
    private CEBreathUI? _breathBar;

    public override void Initialize()
    {
        base.Initialize();
        var gameplayStateLoad = UIManager.GetUIController<GameplayStateLoadController>();
        gameplayStateLoad.OnScreenLoad += OnScreenLoad;
        gameplayStateLoad.OnScreenUnload += OnScreenUnload;
    }

    public void OnStateEntered(GameplayState state)
    {
        _breathSystem = EntityManager.System<CEClientBreathSystem>();
    }

    public void OnStateExited(GameplayState state)
    {
        _breathSystem = null;
    }

    private void OnScreenLoad()
    {
        _breathBar = GetBreathBar();
        if (_breathBar != null)
            _breathBar.Visible = false;
    }

    private void OnScreenUnload()
    {
        if (_breathBar != null)
            _breathBar.Visible = false;

        _breathBar = null;
    }

    private CEBreathUI? GetBreathBar()
    {
        if (UIManager.ActiveScreen is DefaultGameScreen game)
            return game.BreathBar;

        if (UIManager.ActiveScreen is SeparatedChatGameScreen separated)
            return separated.BreathBar;

        if (UIManager.ActiveScreen is CEMinimalismGameScreen minimalism)
            return minimalism.BreathBar;

        return null;
    }

    public override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        _breathBar ??= GetBreathBar();
        if (_breathBar == null)
            return;

        if (_breathSystem == null
            || _player.LocalEntity is not { } player
            || !EntityManager.TryGetComponent<CEBreathComponent>(player, out var breath))
        {
            _breathBar.Visible = false;
            return;
        }

        var fraction = _breathSystem.GetAirFraction((player, breath));

        // Hidden on dry land with full lungs.
        _breathBar.Visible = breath.Submerged || fraction < 1f;
        _breathBar.SetAir(fraction);
    }
}
