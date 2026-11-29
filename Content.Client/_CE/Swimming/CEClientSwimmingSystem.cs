using Content.Shared._CE.Swimming;

namespace Content.Client._CE.Swimming;

/// <summary>
/// Predicts swimming physics. Who swims is decided by the server, which knows the water depths.
/// </summary>
public sealed partial class CEClientSwimmingSystem : CESharedSwimmingSystem;
