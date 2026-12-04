namespace Content.Server._CE.Limbo;

/// <summary>
/// A body of a player in limbo.
/// </summary>
[RegisterComponent, Access(typeof(CELimboSystem))]
public sealed partial class CELimboSoulComponent : Component
{
    [DataField]
    public TimeSpan EnteredAt;
}
