using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Jobs;

/// <summary>
/// Put on the mind of a character which occupies a job slot. A character who got a job beyond the limit
/// has none, so it never turns into a new free slot later.
/// </summary>
[RegisterComponent, Access(typeof(CEJobChangeSystem))]
public sealed partial class CEJobSlotComponent : Component
{
    [DataField]
    public EntityUid Station;

    [DataField]
    public ProtoId<JobPrototype> Job;
}
