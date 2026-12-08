using Content.Server._CE.Procedural.Environs.Buffer;
using Robust.Shared.Noise;

namespace Content.Server._CE.Procedural.Environs.Masks;

/// <summary>
/// Matches cells within <see cref="Radius"/> of the context center, or of the nearest position of <see cref="Point"/>;
/// <see cref="Noise"/> pushes the edge in and out by up to <see cref="NoiseAmplitude"/> tiles.
/// </summary>
public sealed partial class RadiusMask : CEEnvironsMask
{
    private static readonly ISawmill Sawmill = Logger.GetSawmill("ce.environs");

    [DataField(required: true)]
    public float Radius;

    [DataField]
    public string? Point;

    [DataField]
    public FastNoiseLite? Noise;

    [DataField]
    public float NoiseAmplitude;

    [DataField]
    public int Seed;

    private bool _reportedUnknownPoint;

    public override bool Matches(CEEnvironsContext context, CEEnvironsLevel level, int i)
    {
        var tile = context.Buffer.Position(i);
        var radius = Radius;
        if (Noise is not null)
        {
            Noise.SetSeed(context.Seed + Seed);
            var local = tile - context.Center;
            radius += Noise.GetNoise(local.X, local.Y) * NoiseAmplitude;
        }

        var radiusSquared = radius * radius;

        if (Point is null)
            return (tile - context.Center).LengthSquared <= radiusSquared;

        if (!context.Points.TryGetValue(Point, out var positions))
        {
            if (!_reportedUnknownPoint)
                Sawmill.Error($"{nameof(RadiusMask)} references unknown point '{Point}'.");

            _reportedUnknownPoint = true;
            return false;
        }

        foreach (var position in positions)
        {
            if ((tile - position).LengthSquared <= radiusSquared)
                return true;
        }

        return false;
    }
}
