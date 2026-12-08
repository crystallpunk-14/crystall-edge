using Content.Server._CE.Procedural.Environs.Buffer;
using Content.Server._CE.Procedural.Environs.Masks;
using Robust.Shared.Map;
using Robust.Shared.Noise;

namespace Content.Server._CE.Procedural.Environs.Steps;

/// <summary>
/// Cuts holes through the floor where noise clears <see cref="Threshold"/>, only above open floor of the level below and
/// only inside open field, so nothing hangs over a hole and no road falls in.
/// </summary>
public sealed partial class Holes : CEEnvironsStep
{
    [DataField(required: true)]
    public FastNoiseLite Noise = new();

    /// <summary>
    /// Raw noise threshold, about -1..1.
    /// </summary>
    [DataField(required: true)]
    public float Threshold;

    [DataField]
    public List<CEEnvironsMask> Mask = new();

    protected override CEEnvironsPhase DefaultPhase => CEEnvironsPhase.Resources;

    protected override void Apply(CEEnvironsContext context)
    {
        var buffer = context.Buffer;
        var neighbours = new List<int>();
        foreach (var level in context.Levels)
        {
            if (buffer.GetLevel(level.Z - 1) is not { } below)
                continue;

            Noise.SetSeed(context.Seed + 900 + level.Z);
            var holes = new List<int>();
            foreach (var i in context.Cells(level, Mask))
            {
                if (!level.Land(i) || level.Rock(i) || level.Zones[i] != CEEnvironsZone.Field)
                    continue;

                if (!below.Walkable(i) || below.Zones[i] != CEEnvironsZone.Field || below.InCity(i))
                    continue;

                buffer.GetNeighbours(i, neighbours);
                if (neighbours.Exists(n => level.Zones[n] != CEEnvironsZone.Field || level.InCity(n)))
                    continue;

                var local = buffer.Position(i) - context.Center;
                if (Noise.GetNoise(local.X, local.Y) >= Threshold)
                    holes.Add(i);
            }

            foreach (var i in holes)
            {
                level.SetTile(i, Tile.Empty);
            }
        }
    }
}
