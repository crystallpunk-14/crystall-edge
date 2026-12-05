using System.Numerics;
using Content.Shared.DisplacementMap;

namespace Content.Shared._CE.Farming.Planter;

/// <summary>
/// How a plant worn by this planter is fitted onto its body.
/// </summary>
[RegisterComponent]
public sealed partial class CEPlanterWornVisualsComponent : Component
{
    [DataField]
    public Vector2 Offset;

    /// <summary>
    /// Displacement maps keyed by the pattern of <see cref="Components.CEPlantHeadPatternComponent"/>
    /// </summary>
    [DataField]
    public Dictionary<string, DisplacementData> Displacements = new();
}
