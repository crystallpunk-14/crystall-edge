using Content.Server._CE.Procedural.Environs.Buffer;
using Content.Server._CE.Procedural.Environs.Masks;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._CE.Procedural.Environs.Steps;

/// <summary>
/// Replaces entities matching <see cref="From"/>, natural or drawn by the city, with <see cref="To"/>: exactly
/// <see cref="Count"/>, or each with a chance of one in <see cref="Per"/>.
/// </summary>
public sealed partial class Replace : CEEnvironsStep
{
    [DataField(required: true)]
    public EntityMask From = new();

    [DataField(required: true)]
    public EntProtoId To;

    [DataField]
    public int? Count;

    [DataField]
    public float? Per;

    [DataField]
    public float PerStdDev;

    [DataField]
    public List<CEEnvironsMask> Mask = new();

    protected override CEEnvironsPhase DefaultPhase => CEEnvironsPhase.Resources;

    protected override void Apply(CEEnvironsContext context)
    {
        var random = context.CreateRandom();
        var candidates = new List<(CEEnvironsLevel Level, int Cell, CEEnvironsEntity? Extra)>();
        foreach (var level in context.Levels)
        {
            foreach (var i in context.Cells(level, Mask))
            {
                if (level.Entities[i] is { } ent && From.Fits(context.Buffer, ent))
                    candidates.Add((level, i, null));

                if (!level.Extras.TryGetValue(i, out var extras))
                    continue;

                foreach (var extra in extras)
                {
                    if (From.Fits(context.Buffer, extra.Proto))
                        candidates.Add((level, i, extra));
                }
            }
        }

        random.Shuffle(candidates);

        if (Count is { } count)
        {
            for (var k = 0; k < Math.Min(count, candidates.Count); k++)
            {
                Swap(candidates[k]);
            }

            return;
        }

        if (Per is not { } per)
            throw new InvalidOperationException($"{nameof(Replace)} needs either {nameof(Count)} or {nameof(Per)}.");

        var chance = (float) Math.Clamp(1 / random.NextGaussian(per, PerStdDev), 0, 1);
        foreach (var candidate in candidates)
        {
            if (random.Prob(chance))
                Swap(candidate);
        }
    }

    private void Swap((CEEnvironsLevel Level, int Cell, CEEnvironsEntity? Extra) candidate)
    {
        if (candidate.Extra is { } extra)
            extra.Proto = To;
        else
            candidate.Level.SetEntity(candidate.Cell, To);
    }
}
