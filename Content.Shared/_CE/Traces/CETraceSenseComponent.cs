using Robust.Shared.GameStates;

namespace Content.Shared._CE.Traces;

/// <summary>
/// The trace sense is on: the world darkens and traces show up. Added and removed only by the server, from the status effect.
/// Sent to its owner alone, so other players cannot tell who has the sense on.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CETraceSenseComponent : Component
{
    public override bool SendOnlyToOwner => true;
}
