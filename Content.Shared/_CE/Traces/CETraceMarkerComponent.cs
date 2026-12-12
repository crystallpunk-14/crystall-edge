using Robust.Shared.GameStates;

namespace Content.Shared._CE.Traces;

/// <summary>
/// Tells the client that this entity carries trace records, so the sense overlay can outline it.
/// Carries no data: everything readable stays on the server. Added and removed together with the records.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CETraceMarkerComponent : Component;
