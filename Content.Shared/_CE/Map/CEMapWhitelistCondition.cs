using Content.Shared.EntityConditions;
using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Map;

/// <summary>
/// Checks the map the entity is on against a whitelist.
/// </summary>
public sealed partial class CEMapWhitelistConditionSystem : EntityConditionSystem<TransformComponent, CEMapWhitelistCondition>
{
    [Dependency] private EntityWhitelistSystem _whitelist = default!;

    protected override void Condition(Entity<TransformComponent> entity, ref EntityConditionEvent<CEMapWhitelistCondition> args)
    {
        args.Result = entity.Comp.MapUid is { } map && _whitelist.IsWhitelistPass(args.Condition.Whitelist, map);
    }
}

/// <inheritdoc cref="EntityCondition"/>
public sealed partial class CEMapWhitelistCondition : EntityConditionBase<CEMapWhitelistCondition>
{
    [DataField(required: true)]
    public EntityWhitelist Whitelist = new();

    public override string EntityConditionGuidebookText(IPrototypeManager prototype) => string.Empty;
}
