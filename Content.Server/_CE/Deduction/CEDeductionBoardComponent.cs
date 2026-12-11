using Content.Shared._CE.Roles;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Deduction;

/// <summary>
/// A table of residents against secret roles. On an item it holds the marks everyone sees on that item.
/// On a mind it holds the marks of the character's own board, opened through a body with <see cref="Personal"/>.
/// </summary>
[RegisterComponent]
public sealed partial class CEDeductionBoardComponent : Component
{
    /// <summary>
    /// The board shows the marks stored on the viewer's mind and can only be opened by this entity itself.
    /// </summary>
    [DataField]
    public bool Personal;

    /// <summary>
    /// Marks by resident mind. True - has this role, false - does not.
    /// </summary>
    [DataField]
    public Dictionary<EntityUid, Dictionary<ProtoId<CESecretRolePrototype>, bool>> Marks = new();
}
