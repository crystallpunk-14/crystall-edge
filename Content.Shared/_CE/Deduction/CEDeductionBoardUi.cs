using Content.Shared._CE.Roles;
using Content.Shared.Actions;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._CE.Deduction;

[Serializable, NetSerializable]
public enum CEDeductionBoardUiKey : byte
{
    Key,
}

/// <summary>
/// Opens the deduction board built into a character - see the detective secret role.
/// </summary>
public sealed partial class CEOpenDeductionBoardActionEvent : InstantActionEvent;

/// <summary>
/// One resident of the round on a deduction board.
/// </summary>
/// <param name="Marks">True - the owner of the board thinks the resident has this role, false - they ruled it out.</param>
/// <param name="Truth">Every role the resident held this round. Null until the round is over.</param>
[Serializable, NetSerializable]
public sealed record CEDeductionRow(
    NetEntity Resident,
    string Name,
    ProtoId<JobPrototype>? Job,
    Dictionary<ProtoId<CESecretRolePrototype>, bool> Marks,
    List<ProtoId<CESecretRolePrototype>>? Truth);

/// <summary>
/// Asks the server for the content of an opened board. The content is never put into a UI state,
/// since states are sent to everyone who can see the entity.
/// </summary>
[Serializable, NetSerializable]
public sealed class CEDeductionBoardRequestMessage : BoundUserInterfaceMessage;

/// <param name="score">Points the board has earned. Null until the round is over.</param>
[Serializable, NetSerializable]
public sealed class CEDeductionBoardDataMessage(List<CEDeductionRow> rows, int? score)
    : BoundUserInterfaceMessage
{
    public readonly List<CEDeductionRow> Rows = rows;
    public readonly int? Score = score;
}

/// <param name="mark">Null removes the mark.</param>
[Serializable, NetSerializable]
public sealed class CEDeductionBoardMarkMessage(NetEntity resident, ProtoId<CESecretRolePrototype> role, bool? mark)
    : BoundUserInterfaceMessage
{
    public readonly NetEntity Resident = resident;
    public readonly ProtoId<CESecretRolePrototype> Role = role;
    public readonly bool? Mark = mark;
}
