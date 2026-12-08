using Content.Shared._CE.EntityEffect;

namespace Content.Server._CE.PulseProjector;

/// <summary>
/// The entity is shown on pulse projectors only while all <see cref="Conditions"/> pass, with its own look.
/// The city registry does not matter for it.
/// </summary>
[RegisterComponent]
public sealed partial class CEPulseMarkerComponent : Component
{
    /// <summary>
    /// Checked against the body itself. An empty list always passes.
    /// </summary>
    [DataField]
    public List<CEEntityCondition> Conditions = new();

    /// <summary>
    /// Replaces the color of the condition. Null keeps it.
    /// </summary>
    [DataField]
    public Color? Color;

    /// <summary>
    /// Overrides whether the dot blinks. Null keeps the blinking of the condition.
    /// </summary>
    [DataField]
    public bool? Blinks;

    [DataField]
    public float Scale = 1f;
}
