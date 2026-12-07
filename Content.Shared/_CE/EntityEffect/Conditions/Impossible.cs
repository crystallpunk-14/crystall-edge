namespace Content.Shared._CE.EntityEffect.Conditions;

/// <summary>
/// Never passes. Marks things nobody gets directly, e.g. a trade list that only discount postaments sell from.
/// </summary>
public sealed partial class Impossible : CEEntityConditionBase<Impossible>
{
}

public sealed partial class CEImpossibleConditionSystem : CEEntityConditionSystem<Impossible>
{
    protected override void Condition(ref CEEntityConditionEvent<Impossible> args)
    {
        args.Result = false;
    }
}
