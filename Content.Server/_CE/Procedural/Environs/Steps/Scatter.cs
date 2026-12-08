using Content.Server._CE.Procedural.Environs.Buffer;
using Content.Server._CE.Procedural.Environs.Masks;
using Content.Shared.Destructible.Thresholds;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._CE.Procedural.Environs.Steps;

/// <summary>
/// Places <see cref="Entity"/> on random free walkable cells passing <see cref="Mask"/>, picked across all its levels
/// at once: exactly <see cref="Count"/>, or about one per <see cref="Per"/> candidate cells.
/// </summary>
public sealed partial class Scatter : CEEnvironsStep
{
    [DataField(required: true)]
    public EntProtoId Entity;

    [DataField]
    public MinMax Count = new(1, 1);

    /// <summary>
    /// Candidate cells per placed entity; overrides <see cref="Count"/>.
    /// </summary>
    [DataField]
    public float? Per;

    [DataField]
    public float PerStdDev;

    /// <summary>
    /// Minimum distance in tiles between two placed entities on one level.
    /// </summary>
    [DataField]
    public float Spacing;

    /// <summary>
    /// Puts the entity on top of whatever stands in the cell instead of needing a free one.
    /// </summary>
    [DataField]
    public bool Stack;

    [DataField]
    public List<CEEnvironsMask> Mask = new();

    protected override CEEnvironsPhase DefaultPhase => CEEnvironsPhase.Resources;

    protected override void Apply(CEEnvironsContext context)
    {
        var random = context.CreateRandom();
        var candidates = new List<(CEEnvironsLevel Level, int Cell)>();
        foreach (var level in context.Levels)
        {
            foreach (var i in context.Cells(level, Mask))
            {
                if (!level.Walkable(i) || level.Zones[i] is CEEnvironsZone.Road or CEEnvironsZone.Room or CEEnvironsZone.Corridor)
                    continue;

                if (!Stack && level.HasEntities(i))
                    continue;

                candidates.Add((level, i));
            }
        }

        random.Shuffle(candidates);

        var want = Per is { } per
            ? (int) Math.Round(candidates.Count / Math.Max(random.NextGaussian(per, PerStdDev), 1))
            : Count.Next(random);

        var spacingSquared = Spacing * Spacing;
        var placed = new List<(CEEnvironsLevel Level, Vector2i Tile)>();
        foreach (var (level, i) in candidates)
        {
            if (placed.Count >= want)
                break;

            var tile = context.Buffer.Position(i);
            if (Spacing > 0 && TooClose(placed, level, tile, spacingSquared))
                continue;

            if (Stack)
                level.AddExtra(i, new CEEnvironsEntity(Entity));
            else
                level.SetEntity(i, Entity);

            placed.Add((level, tile));
        }
    }

    private static bool TooClose(List<(CEEnvironsLevel Level, Vector2i Tile)> placed, CEEnvironsLevel level, Vector2i tile, float spacingSquared)
    {
        foreach (var other in placed)
        {
            if (other.Level == level && (other.Tile - tile).LengthSquared < spacingSquared)
                return true;
        }

        return false;
    }
}
