namespace Content.Server._CE.Limbo;

/// <summary>
/// A body whose player has been waiting in it dead, with the action to give up and move on to limbo.
/// </summary>
[RegisterComponent, Access(typeof(CELimboSystem))]
public sealed partial class CEDeadInBodyComponent : Component
{
    [DataField]
    public EntityUid? Action;
}
