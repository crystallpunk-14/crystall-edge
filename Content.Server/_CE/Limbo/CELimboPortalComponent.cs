namespace Content.Server._CE.Limbo;

/// <summary>
/// A way out of limbo, used by a soul after a confirmation.
/// </summary>
[RegisterComponent]
public sealed partial class CELimboPortalComponent : Component
{
    [DataField(required: true)]
    public CELimboExit Exit;

    [DataField(required: true)]
    public LocId ConfirmTitle;

    [DataField(required: true)]
    public LocId ConfirmText;
}

public enum CELimboExit : byte
{
    Observer,
    Lobby,
}
