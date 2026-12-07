using Content.Shared.Mind;
using Content.Shared.Roles;
using Content.Shared.Roles.Jobs;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.EntityEffect.Conditions;

/// <summary>
/// Passes when the current job of the entity's mind is one of <see cref="Jobs"/> or belongs to one of
/// <see cref="Departments"/>.
/// </summary>
public sealed partial class HasJob : CEEntityConditionBase<HasJob>
{
    [DataField]
    public List<ProtoId<JobPrototype>> Jobs = new();

    [DataField]
    public List<ProtoId<DepartmentPrototype>> Departments = new();
}

public sealed partial class CEHasJobConditionSystem : CEEntityConditionSystem<HasJob>
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedJobSystem _job = default!;

    protected override void Condition(ref CEEntityConditionEvent<HasJob> args)
    {
        if (!_mind.TryGetMind(args.Entity, out var mindId, out _) ||
            !_job.MindTryGetJobId(mindId, out var current) ||
            current is not { } job)
            return;

        if (args.Condition.Jobs.Contains(job))
        {
            args.Result = true;
            return;
        }

        foreach (var id in args.Condition.Departments)
        {
            if (!_proto.Resolve(id, out var department) || !department.Roles.Contains(job))
                continue;

            args.Result = true;
            return;
        }
    }
}
