using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._CE.PulseProjector;

/// <summary>
/// Machine that shows the body of every registered resident on its island, together with its condition.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
[Access(typeof(CEPulseProjectorSystem))]
public sealed partial class CEPulseProjectorComponent : Component
{
    [DataField]
    public TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextUpdate = TimeSpan.Zero;
}
