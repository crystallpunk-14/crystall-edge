using Robust.Shared.Prototypes;

namespace Content.Shared._CE.EntityEffect.Conditions;

/// <summary>
/// Passes when the entity is parented directly to its grid, i.e. it is not inside a container, buckled or riding something.
/// This is the same requirement z-physics has for changing height.
/// </summary>
public sealed partial class ParentIsGrid : CEEntityConditionBase<ParentIsGrid>
{
    public override string GetDescription(IEntityManager entityManager, IPrototypeManager prototype) =>
        Loc.GetString(Inverted ? "ce-entity-condition-parent-is-grid-inverted" : "ce-entity-condition-parent-is-grid");
}

public sealed partial class CEParentIsGridConditionSystem : CEEntityConditionSystem<ParentIsGrid>
{
    protected override void Condition(ref CEEntityConditionEvent<ParentIsGrid> args)
    {
        var xform = Transform(args.Entity);
        args.Result = xform.ParentUid == xform.GridUid;
    }
}
