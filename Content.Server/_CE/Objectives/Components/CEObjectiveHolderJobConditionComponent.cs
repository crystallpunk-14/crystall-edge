using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Objectives.Components;

/// <summary>
/// Marks an objective that is complete while its holder has <see cref="Job"/> - see
/// <see cref="Content.Server._CE.Objectives.Systems.CEObjectiveHolderJobConditionSystem"/>.
/// </summary>
[RegisterComponent]
public sealed partial class CEObjectiveHolderJobConditionComponent : Component
{
    [DataField(required: true)]
    public ProtoId<JobPrototype> Job;

    [DataField]
    public EntityUid? Holder;
}
