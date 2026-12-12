namespace Content.Shared._CE.Traces;

/// <summary>
/// Status effect that is the trace sense: while it lasts, the world darkens and traces are shown and can be read.
/// Seeing the traces at all is up to the visibility layer the effect gives, see
/// <see cref="Content.Shared._CE.StatusEffect.Eye.CEViewLayerStatusEffectComponent"/>.
/// </summary>
[RegisterComponent]
public sealed partial class CETraceSenseStatusEffectComponent : Component;
