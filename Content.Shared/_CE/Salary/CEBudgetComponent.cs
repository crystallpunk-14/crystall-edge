namespace Content.Shared._CE.Salary;

/// <summary>
/// On a station with city records: what the budgets of the working departments grow with.
/// </summary>
[RegisterComponent]
public sealed partial class CEBudgetComponent : Component
{
    /// <summary>
    /// The most players that were online at once during the round. Only grows.
    /// </summary>
    [DataField]
    public int PeakOnline;
}
