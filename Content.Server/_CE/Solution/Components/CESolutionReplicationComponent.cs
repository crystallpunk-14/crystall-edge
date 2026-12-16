using Content.Shared.FixedPoint;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._CE.Solution.Components;

/// <summary>
/// Periodically tops up the solution of this entity with more of what it already contains, keeping the proportions.
/// An empty solution stays empty.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class CESolutionReplicationComponent : Component
{
    [DataField]
    public FixedPoint2 Amount = 1;

    [DataField]
    public TimeSpan Interval = TimeSpan.FromSeconds(10);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextReplication;
}
