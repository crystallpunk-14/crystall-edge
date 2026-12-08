using Content.Server._CE.Procedural.Generation.Distance;
using Content.Shared.Maps;
using Robust.Shared.Noise;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Procedural.Environs.Steps;

/// <summary>
/// The island: ground on the surface and rock-filled stone on every level below. The seeded noise is blended toward
/// <c>1 - distance</c>, and a level has land where the value reaches its threshold. Leaves the surface field in
/// <see cref="Buffer.CEEnvironsBuffer.Shore"/> for later relief steps.
/// </summary>
public sealed partial class Island : CEEnvironsStep
{
    /// <summary>
    /// Area the falloff is stretched over, centered on the context center.
    /// </summary>
    [DataField(required: true)]
    public Vector2i Size;

    [DataField(required: true)]
    public ICEDistanceConfig DistanceConfig = default!;

    [DataField(required: true)]
    public FastNoiseLite Noise = new();

    /// <summary>
    /// Threshold of every level with land; level 0 is the surface.
    /// </summary>
    [DataField(required: true)]
    public Dictionary<int, float> Thresholds = new();

    [DataField(required: true)]
    public ProtoId<ContentTileDefinition> Tile;

    [DataField(required: true)]
    public ProtoId<ContentTileDefinition> Stone;

    [DataField(required: true)]
    public EntProtoId Rock;

    protected override CEEnvironsPhase DefaultPhase => CEEnvironsPhase.Relief;

    protected override void Apply(CEEnvironsContext context)
    {
        var buffer = context.Buffer;
        var random = context.CreateRandom();
        Noise.SetSeed(context.Seed);

        var field = new float[buffer.Count];
        for (var i = 0; i < field.Length; i++)
        {
            var local = buffer.Position(i) - context.Center;
            var distance = DistanceConfig.GetDistance(2f * local.X / Size.X, 2f * local.Y / Size.Y);
            field[i] = MathHelper.Lerp(Noise.GetNoise(local.X, local.Y), 1f - distance, DistanceConfig.BlendWeight);
        }

        var surface = Thresholds.GetValueOrDefault(0);
        var shore = new float[buffer.Count];
        for (var i = 0; i < field.Length; i++)
        {
            shore[i] = field[i] - surface;
        }

        buffer.Shore = shore;

        foreach (var level in context.Levels)
        {
            if (!Thresholds.TryGetValue(level.Z, out var threshold))
                continue;

            for (var i = 0; i < field.Length; i++)
            {
                if (field[i] < threshold || !context.InRegion(level, i))
                    continue;

                level.SetTile(i, context.GetTile(level.Z == 0 ? Tile : Stone, random));
                if (level.Z < 0)
                    level.SetEntity(i, Rock);
            }
        }
    }
}
