using Robust.Shared.GameStates;

namespace Content.Shared._CE.Farming.Components;

/// <summary>
/// The plant grows from a tile: it needs suitable soil, feeds on it, dies when unanchored and can spread.
/// Replaced by <see cref="CEPlantPottedComponent"/> when planted into a planter.
/// </summary>
[RegisterComponent, NetworkedComponent, Access(typeof(CESharedFarmingSystem))]
public sealed partial class CEPlantRootedComponent : Component
{
    /// <summary>
    /// Passive resource the tile under the plant gives per update
    /// </summary>
    public float? CachedResource;
}
