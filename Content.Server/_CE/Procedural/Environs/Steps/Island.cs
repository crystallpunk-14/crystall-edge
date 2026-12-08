using Content.Shared.Maps;
using Robust.Shared.Noise;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Procedural.Environs.Steps;

/// <summary>
/// The island: ground on the surface and rock-filled stone on every level below, shrinking with depth.
/// Leaves its field in <see cref="Buffer.CEEnvironsBuffer.Shore"/> for later relief steps.
/// </summary>
public sealed partial class Island : CEEnvironsStep
{
    /// <summary>
    /// Distance from the center where the plain field reaches zero, in tiles.
    /// </summary>
    [DataField(required: true)]
    public float Radius;

    /// <summary>
    /// How far <see cref="Noise"/> pushes the shore in and out, in field units.
    /// </summary>
    [DataField]
    public float Shore = 0.35f;

    [DataField(required: true)]
    public FastNoiseLite Noise = new();

    /// <summary>
    /// Field each level below the surface loses, so the island narrows going down.
    /// </summary>
    [DataField]
    public float Shrink = 0.03f;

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
            field[i] = 1f - local.Length / Radius + Noise.GetNoise(local.X, local.Y) * Shore;
        }

        buffer.Shore = field;

        foreach (var level in context.Levels)
        {
            if (level.Z > 0)
                continue;

            var min = -level.Z * Shrink;
            for (var i = 0; i < field.Length; i++)
            {
                if (field[i] <= min || !context.InRegion(level, i))
                    continue;

                level.SetTile(i, context.GetTile(level.Z == 0 ? Tile : Stone, random));
                if (level.Z < 0)
                    level.SetEntity(i, Rock);
            }
        }
    }
}
