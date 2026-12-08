using Content.Shared.Maps;
using Robust.Shared.Noise;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Procedural.Environs.Steps;

/// <summary>
/// Mountains as one height field ringing the city: level k has a floor where the height passes <see cref="At"/>[k-1]
/// and rock where it passes <see cref="At"/>[k]. Needs <see cref="Island"/> before it.
/// </summary>
public sealed partial class Mountains : CEEnvironsStep
{
    /// <summary>
    /// Distance from the center where the ridge peaks, in tiles.
    /// </summary>
    [DataField(required: true)]
    public float Ring;

    /// <summary>
    /// Distance from the ridge where its pull fades out, in tiles.
    /// </summary>
    [DataField(required: true)]
    public float Width;

    /// <summary>
    /// Share of the ridge in the height; the rest is noise.
    /// </summary>
    [DataField]
    public float Weight = 0.5f;

    [DataField(required: true)]
    public FastNoiseLite Noise = new();

    /// <summary>
    /// Height thresholds (0..1) of the levels above the surface, from level 1 up.
    /// </summary>
    [DataField(required: true)]
    public List<float> At = new();

    /// <summary>
    /// Flat margin kept around the city, in tiles.
    /// </summary>
    [DataField]
    public float FlatCity = 12f;

    /// <summary>
    /// Field of <see cref="Island"/> below which the coast stays flat.
    /// </summary>
    [DataField]
    public float FlatShore = 0.08f;

    [DataField(required: true)]
    public ProtoId<ContentTileDefinition> Top;

    [DataField(required: true)]
    public ProtoId<ContentTileDefinition> Stone;

    [DataField(required: true)]
    public EntProtoId Rock;

    protected override CEEnvironsPhase DefaultPhase => CEEnvironsPhase.Relief;

    protected override void Apply(CEEnvironsContext context)
    {
        var buffer = context.Buffer;
        var random = context.CreateRandom();
        Noise.SetSeed(context.Seed + 3);

        var calm = GetCityRadius(context) + FlatCity;
        var height = new float[buffer.Count];
        for (var i = 0; i < height.Length; i++)
        {
            var local = buffer.Position(i) - context.Center;
            var distance = local.Length;
            if (distance < calm || buffer.Shore is { } shore && shore[i] < FlatShore)
                continue;

            var ring = MathF.Max(0f, 1f - MathF.Abs(distance - Ring) / Width);
            var noise = (Noise.GetNoise(local.X, local.Y) + 1f) / 2f;
            height[i] = noise * (1f - Weight) + ring * Weight;
        }

        foreach (var level in context.Levels)
        {
            var k = level.Z;
            if (k < 0 || k > At.Count)
                continue;

            for (var i = 0; i < height.Length; i++)
            {
                if (!context.InRegion(level, i))
                    continue;

                var floor = k == 0 ? buffer.Shore is null ? level.Land(i) : buffer.Shore[i] > 0f : height[i] > At[k - 1];
                var buried = k < At.Count && height[i] > At[k];
                if (!floor || k == 0 && !buried)
                    continue;

                level.SetTile(i, context.GetTile(buried ? Stone : Top, random));
                level.SetEntity(i, buried ? Rock.Id : null);
            }
        }
    }

    private static float GetCityRadius(CEEnvironsContext context)
    {
        var buffer = context.Buffer;
        var radius = 0f;
        for (var i = 0; i < buffer.Count; i++)
        {
            if (buffer.City[i])
                radius = MathF.Max(radius, (buffer.Position(i) - context.Center).Length);
        }

        return radius;
    }
}
