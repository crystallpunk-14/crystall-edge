using Robust.Shared.GameStates;

namespace Content.Shared._CE.Projectiles;

/// <summary>
/// The projectile is too big to fly over lying targets: it hits them without having been aimed at them.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CEHitsDownedProjectileComponent : Component;
