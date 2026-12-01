namespace Content.Server._CE.Mail;

/// <summary>
///     Parcels a character has not collected yet. Lives on the mind, so it survives the body and every mailbox.
/// </summary>
[RegisterComponent, Access(typeof(CEMailSystem))]
public sealed partial class CEMailQueueComponent : Component
{
    /// <summary>
    ///     Oldest first. The items wait on the mail storage map.
    /// </summary>
    [DataField]
    public List<EntityUid> Parcels = new();
}
