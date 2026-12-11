namespace Content.Server._CE.Objectives.Components;

/// <summary>
/// Marks an objective completed by guessing enough secret roles on the holder's deduction board.
/// Stays at zero until the round is over, so the progress never tells which guesses are right.
/// </summary>
[RegisterComponent]
public sealed partial class CEObjectiveDeductionConditionComponent : Component
{
    [DataField]
    public EntityUid? Mind;
}
