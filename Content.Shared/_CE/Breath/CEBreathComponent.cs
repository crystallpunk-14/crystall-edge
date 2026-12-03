using Content.Shared.Damage;
using Robust.Shared.GameStates;

namespace Content.Shared._CE.Breath;

/// <summary>
/// Breath held under water. A mob submerged in a full tile of water uses up its air; once it runs out the mob
/// suffocates and takes damage. Out of the water the air comes back quickly.
/// Doesn't use the atmos respiration: only water decides whether the mob can breathe.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(fieldDeltas: true)]
[Access(typeof(CESharedBreathSystem))]
public sealed partial class CEBreathComponent : Component
{
    /// <summary>
    /// Seconds of air in full lungs.
    /// </summary>
    [DataField]
    public float MaxAir = 180f;

    /// <summary>
    /// Air used per second under water.
    /// </summary>
    [DataField]
    public float DrainRate = 1f;

    /// <summary>
    /// Air regained per second out of the water.
    /// </summary>
    [DataField]
    public float RecoverRate = 30f;

    /// <summary>
    /// Air left at <see cref="UpdatedAt"/>. The current value is extrapolated with <see cref="Rate"/>,
    /// so the component only needs to be sent when the mob dives, surfaces, runs out of air or fills up again.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float Air = 180f;

    /// <summary>
    /// How fast the air changes from <see cref="Air"/> on: negative while submerged.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float Rate;

    [DataField, AutoNetworkedField]
    public TimeSpan UpdatedAt;

    /// <summary>
    /// The mob's head is under water.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Submerged;

    /// <summary>
    /// Damage dealt every <see cref="DamageInterval"/> while submerged without air.
    /// </summary>
    [DataField]
    public DamageSpecifier SuffocationDamage = new()
    {
        DamageDict = { ["Asphyxiation"] = 4 },
    };

    [DataField]
    public TimeSpan DamageInterval = TimeSpan.FromSeconds(1);

    [DataField]
    public TimeSpan NextDamage;

    /// <summary>
    /// The mob has already been told it is suffocating during this dive.
    /// </summary>
    [DataField]
    public bool Suffocating;
}
