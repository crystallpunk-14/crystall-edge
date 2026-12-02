using Content.Shared._CE.Chancery;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Salary;

/// <summary>
/// The salary assigned to a character, on its mind. It only means something in the department it was assigned in:
/// a change of the job clears it. What is not assigned is shared out equally at dawn.
/// </summary>
[RegisterComponent]
public sealed partial class CESalaryComponent : Component
{
    [DataField]
    public ProtoId<CEWorkDepartmentPrototype>? Department;

    /// <summary>
    /// Coins paid at every dawn, in the smallest coins.
    /// </summary>
    [DataField]
    public int Amount;
}
