/*
 * This file is sublicensed under MIT License
 * https://github.com/space-wizards/space-station-14/blob/master/LICENSE.TXT
 */

using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.ZLevels.Flight.Components;

/// <summary>
/// A basic component that allows entities to fly between z-levels.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(fieldDeltas: true), Access(typeof(CESharedZFlightSystem))]
public sealed partial class CEZFlyerComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Active;

    [DataField, AutoNetworkedField]
    public int TargetMapHeight = 0;

    /// <summary>
    /// Top speed, in levels per second.
    /// </summary>
    [DataField]
    public float FlightSpeed = 1.5f;

    /// <summary>
    /// Speed, in levels per second, for every level left to the hover height: the flyer slows down as it comes in.
    /// Null: <see cref="FlightSpeed"/>.
    /// </summary>
    [DataField]
    public float? Braking;

    /// <summary>
    /// How high over <see cref="TargetMapHeight"/> the flyer hovers.
    /// </summary>
    [DataField]
    public float HoverHeight = 0.2f;

    /// <summary>
    /// The flyer keeps between these heights over <see cref="TargetMapHeight"/>. Not for a <see cref="Rigid"/> one.
    /// </summary>
    [DataField]
    public float MinHeight = 0.1f;

    /// <inheritdoc cref="MinHeight"/>
    [DataField]
    public float MaxHeight = 0.9f;

    /// <summary>
    /// How close, in levels, to its hover height the flyer has arrived. See <see cref="Traveling"/>.
    /// </summary>
    [DataField]
    public float ArrivalTolerance = 0.02f;

    /// <summary>
    /// The flyer is on its way to its hover height, further from it than <see cref="ArrivalTolerance"/>.
    /// <see cref="Content.Shared._CE.ZLevels.Flight.CEFlightDepartedEvent"/> and <see cref="Content.Shared._CE.ZLevels.Flight.CEFlightArrivedEvent"/> are raised when it changes.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Traveling;

    /// <summary>
    /// The flyer takes its speed at once instead of speeding up and slowing down smoothly, so it comes to its hover
    /// height without swinging past it: a machine, like a lift platform, rather than wings.
    /// </summary>
    [DataField]
    public bool Rigid;

    [DataField]
    public float DefaultGravityIntensity = 1f;

    /// <summary>
    /// Spawned on client only every tick in flight state
    /// </summary>
    [DataField]
    public EntProtoId? FlightVfx;

    [DataField]
    public TimeSpan NextVfx = TimeSpan.Zero;
}
