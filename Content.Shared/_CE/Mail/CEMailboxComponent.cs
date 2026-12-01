using Content.Shared.Item;
using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Mail;

/// <summary>
///     A mailbox: sends held items to residents of the city and hands the user their own parcels.
///     All mailboxes share one network, so they hold nothing themselves.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CEMailboxComponent : Component
{
    /// <summary>
    ///     Items that can be sent.
    /// </summary>
    [DataField(required: true)]
    public EntityWhitelist Whitelist = new();

    [DataField]
    public ProtoId<ItemSizePrototype> MaxItemSize = "Normal";

    [DataField]
    public SoundSpecifier? SendSound;

    [DataField]
    public SoundSpecifier? TakeSound;
}
