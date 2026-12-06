using Robust.Shared.GameStates;

namespace Content.Shared._CE.Alchemy;

/// <summary>
/// A container whose raw reagents are absorbed into the recipe of its alchemy mixture
/// right when they are added.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CEAlchemyVesselComponent : Component;
