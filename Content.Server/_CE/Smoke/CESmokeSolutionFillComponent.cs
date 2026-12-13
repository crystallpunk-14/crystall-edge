namespace Content.Server._CE.Smoke;

/// <summary>
/// Added to reagent clouds to pace how often they fill what stands in them.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
[Access(typeof(CESmokeSolutionFillSystem))]
public sealed partial class CESmokeSolutionFillComponent : Component
{
    [DataField, AutoPausedField]
    public TimeSpan NextFillTime;
}
