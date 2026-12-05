using Robust.Shared.GameStates;

namespace Content.Shared._CE.Mail;

/// <summary>
///     Marks a body whose character has parcels waiting. Only its player receives it,
///     so the mailboxes blink for them alone.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CEMailPendingComponent : Component
{
    public override bool SendOnlyToOwner => true;
}
