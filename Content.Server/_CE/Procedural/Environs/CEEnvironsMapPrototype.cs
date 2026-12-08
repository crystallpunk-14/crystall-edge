using Content.Server._CE.Procedural.Environs.Steps;
using Content.Server._CE.Procedural.Generation.Points;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Procedural.Environs;

/// <summary>
/// Environs of one map: the landscape steps around the city and the modifiers layered on top.
/// </summary>
[Prototype("environsMap")]
public sealed partial class CEEnvironsMapPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// Origin of distances, noise and named points.
    /// </summary>
    [DataField(required: true)]
    public Vector2i Center;

    /// <summary>
    /// Generated area around <see cref="Center"/>, in tiles; the drawn city always fits whatever this is.
    /// </summary>
    [DataField(required: true)]
    public Vector2i Size;

    /// <summary>
    /// Named positions rolled once before the steps run, for landscape shaped around them.
    /// </summary>
    [DataField]
    public List<CEProceduralPoint> Points = new();

    [DataField]
    public List<CEEnvironsStep> Steps = new();

    /// <summary>
    /// Modifiers working outside the drawn city.
    /// </summary>
    [DataField]
    public List<ProtoId<CEEnvironsModifierPrototype>> Modifiers = new();

    /// <summary>
    /// Modifiers working only on the cells of the drawn city.
    /// </summary>
    [DataField]
    public List<ProtoId<CEEnvironsModifierPrototype>> CityModifiers = new();
}

/// <summary>
/// A set of steps from any phases that a map switches on as one feature: take a place, fill it, populate it.
/// </summary>
[Prototype("environsModifier")]
public sealed partial class CEEnvironsModifierPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public List<CEEnvironsStep> Steps = new();
}
