using Content.Server._CE.Procedural.Environs.Masks;
using Robust.Shared.Noise;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Procedural.Environs.Steps;

/// <summary>
/// Digs winding passages (ridges of one noise) and chambers (peaks of another) out of <see cref="Rock"/>;
/// every level gets its own pattern. The floor under the dug rock stays.
/// </summary>
public sealed partial class Caves : CEEnvironsStep
{
    [DataField(required: true)]
    public EntProtoId Rock;

    [DataField(required: true)]
    public CECaveNoise Passages = new();

    [DataField(required: true)]
    public CECaveNoise Chambers = new();

    [DataField]
    public List<CEEnvironsMask> Mask = new();

    protected override CEEnvironsPhase DefaultPhase => CEEnvironsPhase.Relief;

    protected override void Apply(CEEnvironsContext context)
    {
        foreach (var level in context.Levels)
        {
            Passages.Noise.SetSeed(context.Seed + 500 + level.Z * 31);
            Chambers.Noise.SetSeed(context.Seed + 700 + level.Z * 31);

            foreach (var i in context.Cells(level, Mask))
            {
                if (level.Entities[i] != Rock.Id)
                    continue;

                var local = context.Buffer.Position(i) - context.Center;
                var ridge = 1f - MathF.Abs(Passages.Noise.GetNoise(local.X, local.Y));
                var chamber = (Chambers.Noise.GetNoise(local.X, local.Y) + 1f) / 2f;
                if (ridge < Passages.Threshold && chamber < Chambers.Threshold)
                    continue;

                level.SetEntity(i, null);
            }
        }
    }
}

/// <summary>
/// Noise with a 0..1 threshold for <see cref="Caves"/>.
/// </summary>
[DataDefinition]
public sealed partial class CECaveNoise
{
    [DataField(required: true)]
    public FastNoiseLite Noise = new();

    [DataField(required: true)]
    public float Threshold;
}
