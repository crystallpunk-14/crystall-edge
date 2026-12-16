using Content.Shared.Standing;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.EntityEffect.Conditions;

/// <summary>
/// Passes when the entity is lying down.
/// </summary>
public sealed partial class IsDown : CEEntityConditionBase<IsDown>
{
    public override string GetDescription(IEntityManager entityManager, IPrototypeManager prototype) =>
        Loc.GetString(Inverted ? "ce-entity-condition-is-down-inverted" : "ce-entity-condition-is-down");
}

public sealed partial class CEIsDownConditionSystem : CEEntityConditionSystem<IsDown>
{
    [Dependency] private StandingStateSystem _standing = default!;

    protected override void Condition(ref CEEntityConditionEvent<IsDown> args)
    {
        args.Result = _standing.IsDown(args.Entity);
    }
}
