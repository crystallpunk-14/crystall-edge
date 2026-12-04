using Content.Shared.Eui;
using Robust.Shared.Serialization;

namespace Content.Shared._CE.Confirm;

[Serializable, NetSerializable]
public sealed class CEConfirmEuiState(LocId title, LocId text) : EuiStateBase
{
    public readonly LocId Title = title;
    public readonly LocId Text = text;
}

[Serializable, NetSerializable]
public sealed class CEConfirmChoiceMessage(bool accepted) : EuiMessageBase
{
    public readonly bool Accepted = accepted;
}
