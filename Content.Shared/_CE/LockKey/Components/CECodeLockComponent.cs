using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._CE.LockKey.Components;

/// <summary>
/// Makes a <see cref="CELockComponent"/> a code lock: its shape is a pin code typed on a keypad, no key is cut for it.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class CECodeLockComponent : Component
{
    /// <summary>
    /// Number of digits in the code.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int Length = 4;

    [DataField]
    public TimeSpan RetryDelay = TimeSpan.FromSeconds(1);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan NextAttempt;

    [DataField]
    public SoundSpecifier FailSound = new SoundPathSpecifier("/Audio/_CE/Effects/lockpick_fail.ogg")
    {
        Params = AudioParams.Default.WithVariation(0.05f),
    };
}
