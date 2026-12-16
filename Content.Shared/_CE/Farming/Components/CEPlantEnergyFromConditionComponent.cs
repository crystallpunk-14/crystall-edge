using Content.Shared._CE.EntityEffect;

namespace Content.Shared._CE.Farming.Components;

/// <summary>
/// The plant receives energy every update while all <see cref="Conditions"/> pass on it.
/// </summary>
[RegisterComponent]
public sealed partial class CEPlantEnergyFromConditionComponent : Component
{
    [DataField]
    public float Energy = 1f;

    /// <summary>
    /// Shown on examine while a condition fails.
    /// </summary>
    [DataField(required: true)]
    public LocId FailExamine;

    [DataField(required: true)]
    public List<CEEntityCondition> Conditions = new();
}
