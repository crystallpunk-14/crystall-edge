using Content.Server._CE.Procedural.Environs.Masks;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom.Prototype.Array;

namespace Content.Server._CE.MobSpawn;

/// <summary>
/// A kind of mob pack the spawn director can buy outside the city.
/// </summary>
[Prototype("mobSpawn")]
public sealed partial class CEMobSpawnPrototype : IPrototype, IInheritingPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [ParentDataField(typeof(AbstractPrototypeIdArraySerializer<CEMobSpawnPrototype>))]
    public string[]? Parents { get; private set; }

    [NeverPushInheritance]
    [AbstractDataField]
    public bool Abstract { get; private set; }

    [DataField(required: true)]
    public EntProtoId Entity;

    /// <summary>
    /// How often the director picks this entry relative to the others.
    /// </summary>
    [DataField]
    public float Weight = 1f;

    /// <summary>
    /// Budget paid for every mob of the pack.
    /// </summary>
    [DataField]
    public float Cost = 1f;

    [DataField]
    public int MinPack = 1;

    [DataField]
    public int MaxPack = 1;

    /// <summary>
    /// Chance that a pack appears already knowing where the players are.
    /// </summary>
    [DataField]
    public float AwareChance = 0.5f;

    /// <summary>
    /// All of them must pass on the spawn cell. Only masks implementing <see cref="ICEWorldMask"/> work here.
    /// </summary>
    [DataField]
    public List<CEEnvironsMask> Masks = new();
}
