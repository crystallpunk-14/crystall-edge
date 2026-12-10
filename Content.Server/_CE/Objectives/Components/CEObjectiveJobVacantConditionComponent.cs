using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Objectives.Components;

/// <summary>
/// Marks an objective that is complete while nobody in play holds <see cref="Job"/> - see
/// <see cref="Content.Server._CE.Objectives.Systems.CEObjectiveJobVacantConditionSystem"/>.
/// </summary>
[RegisterComponent]
public sealed partial class CEObjectiveJobVacantConditionComponent : Component
{
    [DataField(required: true)]
    public ProtoId<JobPrototype> Job;
}
