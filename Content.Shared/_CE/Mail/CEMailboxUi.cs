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
public readonly record struct CEMailRecipient(uint RecordId, string Name, string JobTitle);

[Serializable, NetSerializable]
public sealed class CEMailboxUiState(List<CEMailRecipient> recipients) : BoundUserInterfaceState
{
    public readonly List<CEMailRecipient> Recipients = recipients;
}

[Serializable, NetSerializable]
public sealed class CEMailboxSendMessage(NetEntity item, uint recordId) : BoundUserInterfaceMessage
{
    public readonly NetEntity Item = item;
    public readonly uint RecordId = recordId;
}
