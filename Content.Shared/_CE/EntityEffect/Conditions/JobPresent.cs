using Content.Shared._CE.Character;
using Content.Shared.Mind;
using Content.Shared.Roles;
using Content.Shared.Roles.Jobs;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.EntityEffect.Conditions;

/// <summary>
/// Passes when some character that is still in play holds <see cref="Job"/> right now. Checks the whole
/// round, the target entity doesn't matter.
/// </summary>
public sealed partial class JobPresent : CEEntityConditionBase<JobPresent>
{
    [DataField(required: true)]
    public ProtoId<JobPrototype> Job;
}

public sealed partial class CEJobPresentConditionSystem : CEEntityConditionSystem<JobPresent>
{
    [Dependency] private CECharacterSystem _character = default!;
    [Dependency] private SharedJobSystem _job = default!;

    protected override void Condition(ref CEEntityConditionEvent<JobPresent> args)
    {
        var query = EntityQueryEnumerator<CECharacterComponent, MindComponent>();
        while (query.MoveNext(out var uid, out var character, out _))
        {
            if (!_job.MindTryGetJobId(uid, out var job) ||
                job != args.Condition.Job ||
                CECharacterSystem.IsEliminated(_character.GetBodyState(character.Body)))
            {
                continue;
            }

            args.Result = true;
            return;
        }
    }
}
