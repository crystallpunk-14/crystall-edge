using Robust.Shared.Prototypes;

namespace Content.Server._CE.Objectives.Components;

/// <summary>
/// Objective that succeeds while more than <see cref="Share"/> of the living player characters have
/// <see cref="StatusEffect"/>.
/// </summary>
[RegisterComponent]
public sealed partial class CEObjectiveStatusEffectShareConditionComponent : Component
{
    [DataField(required: true)]
    public EntProtoId StatusEffect;

    /// <summary>
    /// The share of the living that has to be exceeded, e.g. 0.5 for "more than half".
    /// </summary>
    [DataField]
    public float Share = 0.5f;
}
