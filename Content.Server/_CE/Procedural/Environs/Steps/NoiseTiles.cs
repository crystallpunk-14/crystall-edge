using Content.Server._CE.Procedural.Environs.Masks;
using Content.Server._CE.Procedural.Generation.Distance;
using Content.Shared.Maps;
using Robust.Shared.Noise;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Procedural.Environs.Steps;

/// <summary>
/// Paints tiles by noise blended toward distance from the center: the seeded noise leans toward
/// <c>1 - distance</c> (see <see cref="DistanceConfig"/>), and the first <see cref="Fill"/> entry whose threshold
/// the value clears places its tile. <c>Space</c> cuts the cell out.
/// </summary>
public sealed partial class NoiseTiles : CEEnvironsStep
{
    /// <summary>
    /// Area to sample, centered on the context center.
    /// </summary>
    [DataField(required: true)]
    public Vector2i Size;

    /// <summary>
    /// Radial falloff blended into the noise. Null = pure noise.
    /// </summary>
    [DataField]
    public ICEDistanceConfig? DistanceConfig;

    [DataField(required: true)]
    public List<CENoiseTileFill> Fill = new();

    [DataField]
    public List<CEEnvironsMask> Mask = new();

    protected override CEEnvironsPhase DefaultPhase => CEEnvironsPhase.Relief;

    protected override void Apply(CEEnvironsContext context)
    {
        var random = context.CreateRandom();
        foreach (var fill in Fill)
        {
            fill.Noise.SetSeed(context.Seed);
        }

        var area = Box2i.FromDimensions(-Size / 2, Size);
        var width = (float) area.Width;
        var height = (float) area.Height;

        foreach (var level in context.Levels)
        {
            for (var x = area.Left; x <= area.Right; x++)
            {
                for (var y = area.Bottom; y <= area.Top; y++)
                {
                    var i = context.Buffer.Index(context.Center + new Vector2i(x, y));
                    if (i < 0 || !context.InRegion(level, i) || !CEEnvironsMask.PassesAll(context, level, i, Mask))
                        continue;

                    foreach (var fill in Fill)
                    {
                        var value = fill.Noise.GetNoise(x, y);
                        if (DistanceConfig is not null)
                        {
                            var distance = DistanceConfig.GetDistance(2f * x / width, 2f * y / height);
                            value = MathHelper.Lerp(value, 1f - distance, DistanceConfig.BlendWeight);
                        }

                        if (value < fill.Threshold)
                            continue;

                        level.SetTile(i, context.GetTile(fill.Tile, random));
                        break;
                    }
                }
            }
        }
    }
}

[DataDefinition]
public sealed partial class CENoiseTileFill
{
    /// <summary>
    /// Tile is placed where the blended value is at or above this.
    /// </summary>
    [DataField]
    public float Threshold;

    [DataField(required: true)]
    public ProtoId<ContentTileDefinition> Tile;

    [DataField(required: true)]
    public FastNoiseLite Noise = new();
}
