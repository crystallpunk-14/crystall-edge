using System.Diagnostics.CodeAnalysis;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Chancery;

/// <summary>
/// A department with a head: the only kind of department that hires, fires and changes heads by forms.
/// The staff are the jobs of the department except the head, so a new job joins the department by its own prototype.
/// </summary>
[Prototype("workDepartment")]
public sealed partial class CEWorkDepartmentPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// The department that lists the jobs and gives the name.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<DepartmentPrototype> Department;

    /// <summary>
    /// The job that leads the department, whoever holds it is the head.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<JobPrototype> Head;

    /// <summary>
    /// What the department gets at every dawn whatever its staff: the base of the budget.
    /// </summary>
    [DataField]
    public int BaseBudget = 50;

    /// <summary>
    /// How much the budget grows for every player of the peak online of the round.
    /// </summary>
    [DataField]
    public int BudgetPerPeak = 5;

    public int GetBudget(int peakOnline)
    {
        return BaseBudget + BudgetPerPeak * peakOnline;
    }

    public static bool TryFindByJob(IPrototypeManager proto,
        string? job,
        [NotNullWhen(true)] out CEWorkDepartmentPrototype? result)
    {
        result = null;
        if (string.IsNullOrEmpty(job))
            return false;

        foreach (var work in proto.EnumeratePrototypes<CEWorkDepartmentPrototype>())
        {
            if (work.Head.Id == job || work.IsStaff(proto, job))
            {
                result = work;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// A job of the department that is not the head.
    /// </summary>
    public bool IsStaff(IPrototypeManager proto, string? job)
    {
        if (string.IsNullOrEmpty(job) || Head.Id == job || !proto.TryIndex(Department, out var department))
            return false;

        foreach (var role in department.Roles)
        {
            if (role.Id == job)
                return true;
        }

        return false;
    }
}
