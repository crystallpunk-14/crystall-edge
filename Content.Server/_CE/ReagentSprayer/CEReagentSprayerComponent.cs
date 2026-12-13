using Content.Shared.FixedPoint;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.ReagentSprayer;

/// <summary>
/// While anchored and powered, releases a portion of its tank as a reagent cloud, one cloud after another.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
[Access(typeof(CEReagentSprayerSystem))]
public sealed partial class CEReagentSprayerComponent : Component
{
    [DataField]
    public string Solution = "tank";

    /// <summary>
    /// How much of the tank goes into a single cloud.
    /// </summary>
    [DataField]
    public FixedPoint2 Portion = 10;

    /// <summary>
    /// Portions selectable through verbs.
    /// </summary>
    [DataField]
    public List<FixedPoint2> AvailablePortions = new() { 5, 10, 20 };

    [DataField]
    public EntProtoId SmokeProto = "CEAlchemyMist";

    /// <summary>
    /// How long a cloud lingers, and the pause between clouds: overlapping clouds do not add up predictably.
    /// Must match the despawn lifetime of <see cref="SmokeProto"/>.
    /// </summary>
    [DataField]
    public TimeSpan CloudDuration = TimeSpan.FromSeconds(10);

    [DataField]
    public SoundSpecifier ClickSound = new SoundPathSpecifier("/Audio/Machines/machine_switch.ogg", AudioParams.Default.WithVolume(-2f));

    [DataField]
    public SoundSpecifier SpraySound = new SoundPathSpecifier("/Audio/Effects/smoke.ogg");

    [DataField, AutoPausedField]
    public TimeSpan NextSprayTime = TimeSpan.Zero;
}
