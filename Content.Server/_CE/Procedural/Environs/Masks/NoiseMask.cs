using Content.Server._CE.Procedural.Environs.Buffer;
using Robust.Shared.Noise;

namespace Content.Server._CE.Procedural.Environs.Masks;

/// <summary>
/// Matches wherever seeded noise clears <see cref="Threshold"/> (raw noise, about -1..1): veins in random places.
/// <see cref="Seed"/> is added to the step's seed; <see cref="PerLevel"/> gives every level its own pattern.
/// </summary>
public sealed partial class NoiseMask : CEEnvironsMask
{
    [DataField(required: true)]
    public FastNoiseLite Noise = new();

    [DataField(required: true)]
    public float Threshold;

    [DataField]
    public int Seed;

    [DataField]
    public bool PerLevel;

    public override bool Matches(CEEnvironsContext context, CEEnvironsLevel level, int i)
    {
        Noise.SetSeed(context.Seed + Seed + (PerLevel ? level.Z * 131 : 0));
        var local = context.Buffer.Position(i) - context.Center;
        return Noise.GetNoise(local.X, local.Y) >= Threshold;
    }
}

/// <summary>
/// Runs <see cref="Masks"/> on the same cell of the level <see cref="Offset"/> away, e.g. -1: "only where the cave below
/// is open". Never matches when that level doesn't exist.
/// </summary>
public sealed partial class LevelOffsetMask : CEEnvironsMask
{
    [DataField(required: true)]
    public int Offset;

    [DataField(required: true)]
    public List<CEEnvironsMask> Masks = new();

    public override bool Matches(CEEnvironsContext context, CEEnvironsLevel level, int i)
    {
        return context.Buffer.GetLevel(level.Z + Offset) is { } other && PassesAll(context, other, i, Masks);
    }
}
