using Robust.Shared.GameStates;

namespace Content.Shared._CE.PulseAmulet;

/// <summary>
/// Belt amulet that reports its wearer's position and condition to every pulse projector.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(CEPulseAmuletSystem))]
public sealed partial class CEPulseAmuletComponent : Component
{
    /// <summary>
    /// Who wears the amulet right now. Null when it is not equipped.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? Wearer;
}
