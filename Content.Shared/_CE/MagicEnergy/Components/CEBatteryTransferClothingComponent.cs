namespace Content.Shared._CE.MagicEnergy.Components;

/// <summary>
/// While worn, moves the charge of the clothing's battery into the wearer's battery.
/// Never overcharges the wearer, and spends nothing while the wearer is full.
/// </summary>
[RegisterComponent]
public sealed partial class CEBatteryTransferClothingComponent : Component
{
    /// <summary>
    /// Charge transferred per second.
    /// </summary>
    [DataField]
    public float Rate = 5f;
}
