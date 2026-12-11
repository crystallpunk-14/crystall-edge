using Robust.Shared.GameStates;

namespace Content.Shared._CE.Traces;

/// <summary>
/// Tells the client that this entity is a trace, so the sense overlay can draw a star on its tile
/// or an outline around the item or person it hangs on. Carries no data: everything readable stays on the server.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CETraceMarkerComponent : Component;
