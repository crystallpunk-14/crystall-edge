using Content.Shared.StatusIcon;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._CE.Mail;

[Serializable, NetSerializable]
public enum CEMailboxUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum CEMailboxVisualLayers : byte
{
    Alert,
}

[Serializable, NetSerializable]
public readonly record struct CEMailRecipient(
    uint RecordId,
    string Name,
    string JobTitle,
    ProtoId<JobIconPrototype> JobIcon);

[Serializable, NetSerializable]
public sealed class CEMailboxUiState(List<CEMailRecipient> recipients, Dictionary<NetEntity, uint> ownRecords)
    : BoundUserInterfaceState
{
    public readonly List<CEMailRecipient> Recipients = recipients;

    /// <summary>
    ///     The record of each current user of the window: nobody can send a parcel to themselves.
    /// </summary>
    public readonly Dictionary<NetEntity, uint> OwnRecords = ownRecords;
}

[Serializable, NetSerializable]
public sealed class CEMailboxSendMessage(NetEntity item, uint recordId) : BoundUserInterfaceMessage
{
    public readonly NetEntity Item = item;
    public readonly uint RecordId = recordId;
}
