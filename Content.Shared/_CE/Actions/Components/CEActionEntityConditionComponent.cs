using Content.Shared._CE.EntityEffect;

namespace Content.Shared._CE.Actions.Components;

/// <summary>
/// Blocks the action unless every one of <see cref="Conditions"/> passes.
/// Each condition picks the checked entity with its conditionTarget: the action's target, the user, or the used action provider.
/// </summary>
[RegisterComponent]
public sealed partial class CEActionEntityConditionComponent : Component
{
    [DataField(required: true)]
    public List<CEEntityCondition> Conditions = new();
}
