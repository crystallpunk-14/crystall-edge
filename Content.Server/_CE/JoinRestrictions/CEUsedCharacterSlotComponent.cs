using Robust.Shared.Network;

namespace Content.Server._CE.JoinRestrictions;

/// <summary>
/// Put on a mind created for a character from a profile: its owner can't join with that profile slot again this round.
/// </summary>
[RegisterComponent, Access(typeof(CEJoinRestrictionSystem))]
public sealed partial class CEUsedCharacterSlotComponent : Component
{
    [DataField]
    public NetUserId UserId;

    [DataField]
    public int Slot;
}
