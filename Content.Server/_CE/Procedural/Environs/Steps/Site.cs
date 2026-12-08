using Content.Server._CE.Procedural.Environs.Buffer;
using Content.Shared.Destructible.Thresholds;
using Content.Shared.Maps;
using Robust.Shared.Noise;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._CE.Procedural.Environs.Steps;

/// <summary>
/// Named places outside the city, picked to fit the relief: flat, open, apart from each other and from dungeons.
/// Later steps find them by <see cref="Id"/> through <see cref="Masks.SiteMask"/>, <see cref="Roads"/> leads to them.
/// </summary>
public sealed partial class Site : CEEnvironsStep
{
    private static readonly ISawmill Sawmill = Logger.GetSawmill("ce.environs");

    private const int Attempts = 600;

    /// <summary>
    /// A dungeon entrance keeps places away as if it were a place of this radius.
    /// </summary>
    private const int EntranceRadius = 8;

    /// <summary>
    /// Share of standable ground a spot needs.
    /// </summary>
    private const float MinFlatness = 0.6f;

    [DataField(required: true)]
    public string Id = string.Empty;

    [DataField]
    public MinMax Count = new(1, 1);

    /// <summary>
    /// Tiles from the map center.
    /// </summary>
    [DataField(required: true)]
    public MinMax Distance;

    [DataField]
    public int Level;

    /// <summary>
    /// Takes the highest level above the ground that has a fitting spot instead of <see cref="Level"/>.
    /// </summary>
    [DataField]
    public bool Peak;

    [DataField]
    public int Radius = 5;

    /// <summary>
    /// Desired free space to other places, in tiles.
    /// </summary>
    [DataField]
    public float Gap = 18f;

    /// <summary>
    /// Whether <see cref="Roads"/> leads here.
    /// </summary>
    [DataField]
    public bool Path = true;

    /// <summary>
    /// Needs flat open ground. Off for places that sit inside rock, like ore veins.
    /// </summary>
    [DataField]
    public bool Open = true;

    /// <summary>
    /// Clears the circle of the place. Off for places that only mark a spot.
    /// </summary>
    [DataField]
    public bool Clear = true;

    /// <summary>
    /// Floor in the middle of a cleared place.
    /// </summary>
    [DataField]
    public ProtoId<ContentTileDefinition>? Pad;

    [DataField]
    public List<CEEnvironsSiteFeature> Features = new();

    protected override CEEnvironsPhase DefaultPhase => CEEnvironsPhase.Places;

    protected override void Apply(CEEnvironsContext context)
    {
        var random = context.CreateRandom();
        var count = Count.Next(random);
        for (var n = 0; n < count; n++)
        {
            if (FindSpot(context, random) is not { } spot)
            {
                Sawmill.Warning($"No spot for place '{Id}'.");
                continue;
            }

            var (level, tile) = spot;
            context.Buffer.Sites.Add(new CEEnvironsSite(Id, level.Z, tile, Radius, Path));

            if (Clear)
                ClearGround(context, level, tile, random);

            PlaceFeatures(context, level, tile, random);
        }
    }

    private (CEEnvironsLevel Level, Vector2i Tile)? FindSpot(CEEnvironsContext context, IRobustRandom random)
    {
        var levels = new List<CEEnvironsLevel>();
        foreach (var level in context.Levels)
        {
            if (Peak ? level.Z > 0 : level.Z == Level)
                levels.Add(level);
        }

        // Levels come sorted from the bottom, a peak is searched from the top.
        for (var n = levels.Count - 1; n >= 0; n--)
        {
            var level = levels[n];
            Vector2i? best = null;
            var bestScore = float.MinValue;
            for (var attempt = 0; attempt < Attempts; attempt++)
            {
                var tile = RandomTile(context.Center, Distance, random);
                var i = context.Buffer.Index(tile);
                if (i < 0 || context.Buffer.City[i] || !level.Land(i))
                    continue;

                var near = DistanceToPlaces(context.Buffer, tile);
                if (near < Gap * 0.4f || TouchesDungeon(level, tile, Radius + 2))
                    continue;

                var flatness = Open ? Flatness(level, tile) : 0.9f;
                if (flatness <= MinFlatness)
                    continue;

                // Places spread around the city instead of clumping.
                var score = flatness * 3f + MathF.Min(1f, near / (Gap * 3f));
                if (score <= bestScore)
                    continue;

                best = tile;
                bestScore = score;
            }

            if (best is { } found)
                return (level, found);
        }

        return null;
    }

    private static Vector2i RandomTile(Vector2i center, MinMax ring, IRobustRandom random)
    {
        var angle = random.NextFloat() * MathF.Tau;
        var distance = ring.Min + random.NextFloat() * (ring.Max - ring.Min);
        return center + new Vector2i(
            (int) MathF.Round(MathF.Cos(angle) * distance),
            (int) MathF.Round(MathF.Sin(angle) * distance));
    }

    private float DistanceToPlaces(CEEnvironsBuffer buffer, Vector2i tile)
    {
        var nearest = float.MaxValue;
        foreach (var site in buffer.Sites)
        {
            nearest = MathF.Min(nearest, (tile - site.Tile).Length - site.Radius - Radius);
        }

        foreach (var entrance in buffer.Entrances)
        {
            nearest = MathF.Min(nearest, (tile - entrance.Tile).Length - EntranceRadius - Radius);
        }

        return nearest;
    }

    private static bool TouchesDungeon(CEEnvironsLevel level, Vector2i center, int radius)
    {
        for (var x = -radius; x <= radius; x++)
        {
            for (var y = -radius; y <= radius; y++)
            {
                var i = level.Buffer.Index(center + new Vector2i(x, y));
                if (i >= 0 && level.Zones[i] is CEEnvironsZone.Room or CEEnvironsZone.Corridor)
                    return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Share of standable ground around the spot. Underground rock counts: the place digs its own chamber.
    /// </summary>
    private float Flatness(CEEnvironsLevel level, Vector2i center)
    {
        var good = 0;
        var all = 0;
        for (var x = -Radius; x <= Radius; x += 2)
        {
            for (var y = -Radius; y <= Radius; y += 2)
            {
                all++;
                var i = level.Buffer.Index(center + new Vector2i(x, y));
                if (i >= 0 && level.Land(i) && !level.InCity(i) && (level.Z < 0 || !level.Rock(i)))
                    good++;
            }
        }

        return (float) good / all;
    }

    private void ClearGround(CEEnvironsContext context, CEEnvironsLevel level, Vector2i center, IRobustRandom random)
    {
        var noise = new FastNoiseLite();
        noise.SetSeed(context.Seed + 61);
        noise.SetFrequency(0.2f);

        var reach = Radius + 2;
        for (var x = -reach; x <= reach; x++)
        {
            for (var y = -reach; y <= reach; y++)
            {
                var tile = center + new Vector2i(x, y);
                var i = context.Buffer.Index(tile);
                if (i < 0 || !level.Land(i) || context.Buffer.City[i])
                    continue;

                if (level.Zones[i] is CEEnvironsZone.Room or CEEnvironsZone.Corridor)
                    continue;

                // Ragged edge instead of a perfect circle.
                var distance = new Vector2i(x, y).Length - noise.GetNoise(tile.X, tile.Y) * 2.5f;
                if (distance > Radius)
                    continue;

                level.Clear(i);
                if (Pad is { } pad && distance < Radius * 0.75f)
                    level.SetTile(i, context.GetTile(pad, random));

                level.Zones[i] = CEEnvironsZone.Pad;
            }
        }
    }

    private void PlaceFeatures(CEEnvironsContext context, CEEnvironsLevel level, Vector2i center, IRobustRandom random)
    {
        foreach (var feature in Features)
        {
            var ring = feature.Distance ?? new MinMax(0, Radius);
            var left = feature.Count.Next(random);
            for (var attempt = 0; attempt < Attempts && left > 0; attempt++)
            {
                var i = context.Buffer.Index(RandomTile(center, ring, random));
                if (i < 0 || context.Buffer.City[i] || !level.Walkable(i) || level.HasEntities(i))
                    continue;

                level.SetEntity(i, feature.Entity);
                left--;
            }
        }
    }
}

/// <summary>
/// Something standing around a place.
/// </summary>
[DataDefinition]
public sealed partial class CEEnvironsSiteFeature
{
    [DataField(required: true)]
    public EntProtoId Entity;

    [DataField]
    public MinMax Count = new(1, 1);

    /// <summary>
    /// Tiles from the middle of the place; the whole place when unset.
    /// </summary>
    [DataField]
    public MinMax? Distance;
}
