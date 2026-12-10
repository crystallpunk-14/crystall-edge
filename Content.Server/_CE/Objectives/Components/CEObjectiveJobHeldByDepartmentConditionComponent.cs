using Content.Shared._CE.Roles;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Objectives.Components;

/// <summary>
/// Marks an objective that is complete while a living member of <see cref="Department"/> holds
/// <see cref="Job"/> - see
/// <see cref="Content.Server._CE.Objectives.Systems.CEObjectiveJobHeldByDepartmentConditionSystem"/>.
/// </summary>
[RegisterComponent]
public sealed partial class CEObjectiveJobHeldByDepartmentConditionComponent : Component
{
    [DataField(required: true)]
    public ProtoId<JobPrototype> Job;

    [DataField(required: true)]
    public ProtoId<CESecretDepartmentPrototype> Department;
}
