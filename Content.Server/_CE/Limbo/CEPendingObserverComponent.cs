namespace Content.Server._CE.Limbo;

/// <summary>
/// A player without a character has died in this body and becomes an observer on the next tick.
/// </summary>
[RegisterComponent, Access(typeof(CELimboSystem))]
public sealed partial class CEPendingObserverComponent : Component;
