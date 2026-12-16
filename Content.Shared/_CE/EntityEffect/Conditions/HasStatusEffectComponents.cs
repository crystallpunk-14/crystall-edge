using Content.Shared.StatusEffectNew;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.EntityEffect.Conditions;

/// <summary>
/// Passes when any status effect on the entity has any of <see cref="Components"/>.
/// </summary>
public sealed partial class HasStatusEffectComponents : CEEntityConditionBase<HasStatusEffectComponents>
{
    [DataField(required: true)]
    public ComponentRegistry Components = new();
}

public sealed partial class CEHasStatusEffectComponentsConditionSystem : CEEntityConditionSystem<HasStatusEffectComponents>
{
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    protected override void Condition(ref CEEntityConditionEvent<HasStatusEffectComponents> args)
    {
        foreach (var effect in _statusEffects.EnumerateStatusEffects((args.Entity, null)))
        {
            foreach (var registration in args.Condition.Components.Values)
            {
                if (!HasComp(effect, registration.Component.GetType()))
                    continue;

                args.Result = true;
                return;
            }
        }
    }
}
