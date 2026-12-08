using Content.Server._CE.Procedural.Environs.Buffer;
using Robust.Shared.Noise;

namespace Content.Server._CE.Procedural.Environs.Masks;

/// <summary>
/// A circle of <see cref="Radius"/> tiles; <see cref="Noise"/> pushes its edge in and out by up to
/// <see cref="NoiseAmplitude"/> tiles.
/// </summary>
public abstract partial class CECircleMask : CEEnvironsMask
{
    [DataField(required: true)]
    public float Radius;

    [DataField]
    public FastNoiseLite? Noise;

    [DataField]
    public float NoiseAmplitude;

    [DataField]
    public int Seed;

    protected float GetRadiusSquared(CEEnvironsContext context, Vector2i tile)
    {
        var radius = Radius;
        if (Noise is not null)
        {
            Noise.SetSeed(context.Seed + Seed);
            var local = tile - context.Center;
            radius += Noise.GetNoise(local.X, local.Y) * NoiseAmplitude;
        }

        return radius * radius;
    }
}

/// <summary>
/// Matches cells around the context center.
/// </summary>
public sealed partial class RadiusMask : CECircleMask
{
    public override bool Matches(CEEnvironsContext context, CEEnvironsLevel level, int i)
    {
        var tile = context.Buffer.Position(i);
        return (tile - context.Center).LengthSquared <= GetRadiusSquared(context, tile);
    }
}

/// <summary>
/// Matches cells around any place <see cref="Id"/> picked by <see cref="Steps.Site"/>, on every level. Only steps
/// running after the places phase can find one.
/// </summary>
public sealed partial class SiteMask : CECircleMask
{
    [DataField(required: true)]
    public string Id = string.Empty;

    public override bool Matches(CEEnvironsContext context, CEEnvironsLevel level, int i)
    {
        var tile = context.Buffer.Position(i);
        var radiusSquared = GetRadiusSquared(context, tile);
        foreach (var site in context.Buffer.Sites)
        {
            if (site.Id == Id && (tile - site.Tile).LengthSquared <= radiusSquared)
                return true;
        }

        return false;
    }
}
