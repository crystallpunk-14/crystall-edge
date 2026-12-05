namespace Content.Shared._CE.Salary;

/// <summary>
/// On a station with city records: how the funding of the city is shared. Survives a change of the governor,
/// only the line of the governor is cleared when they leave.
/// </summary>
[RegisterComponent]
public sealed partial class CECityFundingComponent : Component
{
    /// <summary>
    /// What every working department gets, by the id of the department. A department that is not here gets nothing
    /// of its own and only its equal part of what is not shared.
    /// </summary>
    [DataField]
    public Dictionary<string, int> Departments = new();

    /// <summary>
    /// The personal income of the governor.
    /// </summary>
    [DataField]
    public int Governor;
}
