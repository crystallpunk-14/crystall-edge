using Robust.Shared.Audio;

namespace Content.Server._CE.Dispenser;

/// <summary>
/// While anchored and powered, periodically takes one item out of its storage and throws it forward.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
[Access(typeof(CEDispenserSystem))]
public sealed partial class CEDispenserComponent : Component
{
    [DataField]
    public string ContainerId = "storagebase";

    /// <summary>
    /// Current throw distance in tiles.
    /// </summary>
    [DataField]
    public int Range = 3;

    /// <summary>
    /// Throw distances selectable through verbs.
    /// </summary>
    [DataField]
    public List<int> AvailableRanges = new() { 1, 3, 5, 7 };

    [DataField]
    public SoundSpecifier ClickSound = new SoundPathSpecifier("/Audio/Machines/machine_switch.ogg", AudioParams.Default.WithVolume(-2f));

    [DataField]
    public SoundSpecifier ShootSound = new SoundPathSpecifier("/Audio/Effects/thunk.ogg");

    /// <summary>
    /// Played on every cycle that finds nothing to throw.
    /// </summary>
    [DataField]
    public SoundSpecifier EmptySound = new SoundPathSpecifier("/Audio/Weapons/Guns/Empty/lmg_empty.ogg", AudioParams.Default.WithVolume(-8f));

    [DataField]
    public float ThrowSpeed = 10f;

    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(1);

    [DataField, AutoPausedField]
    public TimeSpan NextThrowTime = TimeSpan.Zero;
}
