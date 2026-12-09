using Robust.Shared.Audio;

namespace Content.Server._CE.Power.Components;

/// <summary>
/// Connector (see <see cref="CEToggleableConnectorComponent"/>) that conducts power only while something stands on it.
/// Airborne entities don't press the plate.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class CEPressurePlateComponent : Component
{
    /// <summary>
    /// How long the plate stays pressed after the last entity has left it.
    /// </summary>
    [DataField]
    public TimeSpan ReleaseDelay = TimeSpan.FromSeconds(0.5f);

    [DataField]
    public SoundSpecifier? PressSound;

    [DataField]
    public SoundSpecifier? ReleaseSound;

    /// <summary>
    /// Grounded entities currently standing on the plate.
    /// </summary>
    public HashSet<EntityUid> Pressers = new();

    public bool Pressed;

    /// <summary>
    /// When the plate pops back up. Null while nothing is counting down.
    /// </summary>
    [AutoPausedField]
    public TimeSpan? ReleaseTime;
}
