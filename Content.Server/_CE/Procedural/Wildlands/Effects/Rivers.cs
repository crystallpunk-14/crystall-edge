using System.Diagnostics;
using System.Linq;
using System.Numerics;
using Content.Server._CE.Procedural.Generation;
using Content.Server._CE.Procedural.Wildlands.Components;
using Content.Server._CE.Water;
using Content.Server.Airtight;
using Content.Shared._CE.Water;
using Content.Shared.Destructible.Thresholds;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Noise;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._CE.Procedural.Wildlands.Effects;

/// <summary>
/// Cuts one river system into the land of the wildlands, shaped by one of <see cref="Presets"/>: a main river running
/// across the island from one edge to the other, and tributaries flowing into it. Tributaries carrying more than
/// <see cref="SmallRiverFlow"/> come in from the edge of the island too. Small ones rise in the hills, as in nature:
/// a spring on a hilltop (best at the foot of higher ground) feeds a shallow brook (<see cref="BrookDepth"/>) that runs
/// over the hill to the edge of its cliff and falls from there into a plunge pool on the ground below, where the river
/// begins. Where no hill offers a way down, a small river rises from a spring on the plain instead.
/// A river is a channel through the floor of the level above <see cref="WaterDepth"/>, full of river water
/// (<see cref="CEWaterSystem.SetRiver"/>) on <see cref="WaterDepth"/>, so its surface lies level with the ground on
/// both banks. Swimmers and floating things are carried downstream.
/// Like real rivers (hydraulic geometry, Leopold and Maddock): the width grows with the square root of the water a
/// river carries and the current with about its tenth power, so the main river widens below every confluence.
/// Tributaries meet it at a sharp angle pointing downstream. Rivers that don't join keep <see cref="Gap"/> tiles of land
/// between them and never cross.
/// The channel on <see cref="WaterDepth"/> gets <see cref="BedTile"/>, and <see cref="BankThickness"/> layers of
/// <see cref="BankWall"/> around it there, so the water stays in its bed instead of flooding the caves.
/// The current blends smoothly along and across the rivers (see <see cref="CurrentSmoothPasses"/>): the water shaders
/// carry their waves along with it, and a sudden change of current would tear the waves apart in a straight line.
/// The courses wind by <see cref="MeanderNoise"/> and shun hills, rock and the city; they only run over land, so a
/// river never hangs over the void.
/// List it after the other modifiers: it clears whatever is anchored in its way, and nothing should be spawned into it.
/// </summary>
public sealed partial class Rivers : ICEWildlandsModifierEffect
{
    /// <summary>
    /// Shapes of river systems; one is picked by weight.
    /// </summary>
    [DataField(required: true)]
    public List<CERiverPreset> Presets = new();

    /// <summary>
    /// Z-level holding the water. The channel is cut through the floor of the level above it.
    /// </summary>
    [DataField]
    public int WaterDepth = -1;

    /// <summary>
    /// Width of a river carrying 1 unit of water, in tiles. Width grows with the square root of the water.
    /// </summary>
    [DataField]
    public float WidthPerFlow = 3f;

    [DataField]
    public float MinWidth = 2f;

    [DataField]
    public float MaxWidth = 9f;

    /// <summary>
    /// Current in the middle of a river carrying 1 unit of water, tiles per second. It slows down towards the banks.
    /// </summary>
    [DataField]
    public float Speed = 1.2f;

    /// <summary>
    /// Shortest the main river may be, in tiles. With no room for it (a tiny island) there are no rivers.
    /// </summary>
    [DataField]
    public int MinLength = 40;

    /// <summary>
    /// Rivers keep this many tiles away from the city.
    /// </summary>
    [DataField]
    public int CityMargin = 8;

    /// <summary>
    /// Tiles of land kept between rivers that don't join.
    /// </summary>
    [DataField]
    public int Gap = 3;

    /// <summary>
    /// Extra cost of a tributary's step through the land alongside other rivers, beyond <see cref="Gap"/>: it heads
    /// for its confluence across the valley instead of running beside the main river.
    /// </summary>
    [DataField]
    public float AlongsideCost = 8f;

    /// <summary>
    /// How far beyond <see cref="Gap"/> <see cref="AlongsideCost"/> reaches.
    /// </summary>
    [DataField]
    public int AlongsideReach = 6;

    /// <summary>
    /// Tributaries carrying at most this much water may rise from a spring inland; bigger ones come in from the edge
    /// of the island, like the main river.
    /// </summary>
    [DataField]
    public float SmallRiverFlow = 1.2f;

    /// <summary>
    /// Springs on the plain (for small rivers with no hill to rise in) lie at least this far from the shore.
    /// </summary>
    [DataField]
    public int SpringShoreDistance = 6;

    /// <summary>
    /// Extra cost of a step, scaled by the meander noise: the higher, the more the rivers wind.
    /// </summary>
    [DataField]
    public float MeanderCost = 10f;

    /// <summary>
    /// Extra cost of running under a hill (a floor on the level above the channel).
    /// </summary>
    [DataField]
    public float HillCost = 30f;

    /// <summary>
    /// Extra cost of cutting through rock (a wall on the ground the channel cuts through).
    /// </summary>
    [DataField]
    public float RockCost = 6f;

    [DataField]
    public FastNoiseLite MeanderNoise = CreateNoise(0.045f, 2);

    /// <summary>
    /// Where a river is a little wider or narrower than its water makes it.
    /// </summary>
    [DataField]
    public FastNoiseLite WidthNoise = CreateNoise(0.03f, 1);

    [DataField]
    public string BedTile = "CESand";

    /// <summary>
    /// Walls the banks are built of on <see cref="WaterDepth"/>, under the ground on both sides of the river.
    /// </summary>
    [DataField]
    public EntProtoId BankWall = "CEWallDirt";

    /// <summary>
    /// Floor laid under bank walls where there was none.
    /// </summary>
    [DataField]
    public string BankTile = "CEDirt";

    /// <summary>
    /// Layers of <see cref="BankWall"/> around the channel.
    /// </summary>
    [DataField]
    public int BankThickness = 2;

    /// <summary>
    /// Passes of averaging every river tile's current with its neighbours'.
    /// </summary>
    [DataField]
    public int CurrentSmoothPasses = 10;

    /// <summary>
    /// Depth of the brooks on the hills small rivers rise as, 1 to 7 like any water. A shallow river keeps to its bed
    /// and only pours out where the ground falls away, so a brook runs over the hilltop without flooding it.
    /// </summary>
    [DataField]
    public int BrookDepth = 3;

    /// <summary>
    /// Current of the brooks, tiles per second. Steep and shallow, mountain brooks run faster than the rivers below.
    /// </summary>
    [DataField]
    public float BrookSpeed = 1.6f;

    /// <summary>
    /// Length of a brook from its spring to the edge of the cliff it falls from, in tiles.
    /// </summary>
    [DataField]
    public MinMax BrookLength = new(6, 20);

    /// <summary>
    /// Floor of a brook's bed: running water washes the soil away down to the rock.
    /// </summary>
    [DataField]
    public string BrookTile = "CEStone";

    /// <summary>
    /// Path points on either side used for the course's direction, so the current follows the river, not each step.
    /// </summary>
    private const int TangentReach = 3;

    /// <summary>
    /// Moving-average passes and radius that round off the grid steps of a course.
    /// </summary>
    private const int SmoothPasses = 4;

    private const int SmoothRadius = 3;

    /// <summary>
    /// Fewest course points between two confluences on the main river.
    /// </summary>
    private const int MinJoinSpacing = 15;

    /// <summary>
    /// Course points over which the main river takes in a tributary's water, growing wider and faster gradually.
    /// </summary>
    private const int JoinRamp = 16;

    /// <summary>
    /// Springs at most this far from the foot of a hill count as rising in the hills.
    /// </summary>
    private const int HillFootReach = 5;

    /// <summary>
    /// How much a spring prefers the foot of a hill over open land.
    /// </summary>
    private const float HillSpringBonus = 0.4f;

    /// <summary>
    /// Springs tried per tributary before giving it up.
    /// </summary>
    private const int TributaryAttempts = 4;

    /// <summary>
    /// Waterfall sites tried per small tributary before it rises on the plain instead.
    /// </summary>
    private const int WaterfallAttempts = 40;

    /// <summary>
    /// How much wider than its river, on each side, the pool a waterfall wears out at its foot is.
    /// </summary>
    private const float PoolMargin = 1f;

    /// <summary>
    /// Share of its river's current the water in a plunge pool keeps: it swirls more than it flows.
    /// </summary>
    private const float PoolCurrent = 0.3f;

    private static readonly Vector2i[] Sides =
    [
        new(1, 0), new(-1, 0), new(0, 1), new(0, -1),
    ];

    /// <summary>
    /// A river's course from its spring to its end, with the water it carries at every point, and the tiles of the
    /// path it was smoothed from: those always carry water, so smoothing can't cut a river in two where its course
    /// rounds a corner of ground it must keep off.
    /// </summary>
    private sealed record Course(List<Vector2> Points, float[] Flow, List<Vector2i>? Spine = null);

    /// <summary>
    /// Everything the course search needs about the land.
    /// </summary>
    private sealed record Terrain(
        HashSet<Vector2i> Land,
        Dictionary<Vector2i, float> Costs,
        Dictionary<Vector2i, int> ShoreDistance,
        HashSet<Vector2i> HillFoot,
        Vector2i Center);

    /// <summary>
    /// The hilltops brooks run over, on the level above the ground: <see cref="Costs"/> of the tiles a brook can take
    /// (ground on all four sides, so it spills nowhere), the lips of the cliffs it can fall from (a hilltop tile with
    /// the ground below in front of it, the way it falls), the tiles at the foot of higher ground, where springs
    /// come out, and all the ground the hills cover.
    /// </summary>
    private sealed record Upland(
        Entity<MapGridComponent> Grid,
        Dictionary<Vector2i, float> Costs,
        List<(Vector2i Lip, Vector2i Direction)> Lips,
        HashSet<Vector2i> HighFoot,
        HashSet<Vector2i> Covered);

    /// <summary>
    /// A brook on the hills, its tiles from the spring to the lip of the cliff, falling in <see cref="Direction"/> into
    /// the head of its river at <see cref="Foot"/> on the ground below.
    /// </summary>
    private sealed record Brook(List<Vector2i> Tiles, Vector2i Direction, Vector2i Foot, float Flow);

    private sealed record Tributary(Course Course, Brook? Brook);

    public void Apply(CEProceduralGenerationContext context, IReadOnlyDictionary<int, EntityUid> levels)
    {
        var stopwatch = Stopwatch.StartNew();
        var entMan = context.EntityManager;
        var log = IoCManager.Resolve<ILogManager>().GetSawmill("ce.wildlands.rivers");

        if (Presets.Count == 0)
            return;

        if (!levels.TryGetValue(WaterDepth, out var bedMap) || !levels.TryGetValue(WaterDepth + 1, out var groundMap))
        {
            log.Error($"Rivers need z-levels {WaterDepth} and {WaterDepth + 1}, the map doesn't have them.");
            return;
        }

        Entity<MapGridComponent> bed = (bedMap, entMan.GetComponent<MapGridComponent>(bedMap));
        Entity<MapGridComponent> ground = (groundMap, entMan.GetComponent<MapGridComponent>(groundMap));
        Entity<MapGridComponent>? hills = levels.TryGetValue(WaterDepth + 2, out var hillsMap)
            ? (hillsMap, entMan.GetComponent<MapGridComponent>(hillsMap))
            : null;
        Entity<MapGridComponent>? peaks = levels.TryGetValue(WaterDepth + 3, out var peaksMap)
            ? (peaksMap, entMan.GetComponent<MapGridComponent>(peaksMap))
            : null;

        var land = GetLand(context, ground);
        if (land.Count == 0)
            return;

        MeanderNoise.SetSeed(context.Seed);
        WidthNoise.SetSeed(context.Seed + 1);

        IRobustRandom random = new RobustRandom();
        random.SetSeed(context.Seed);

        // Rivers keep to the biggest piece of land, so every spring can reach the shore and the main river.
        var mainland = GetLargestPart(land);
        var terrain = new Terrain(
            mainland,
            GetCosts(context, ground, hills, mainland),
            GetShoreDistance(context, ground, mainland),
            GetHillFoot(context, hills, mainland),
            context.Center);
        var upland = GetUpland(context, hills, peaks, mainland);

        var preset = PickPreset(random);
        // Shown by the cewildlands command; stays empty if there turns out to be no room for rivers.
        var info = entMan.EnsureComponent<CEWildlandsRiversComponent>(bed);
        var angle = random.NextFloat(MathF.Tau);
        var direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));

        var mainPath = FindMainRiver(terrain, direction);
        if (mainPath is null || mainPath.Count < MinLength)
        {
            log.Warning($"No room for rivers: the land is too small or the city is in the way.");
            return;
        }

        var mainPoints = SmoothCourse(mainPath.Select(TileCenter).ToList());
        ExtendEnds(mainPoints, true, true);

        // Confluences are planned first: the main river below them is as wide as all the water that joins it.
        var joins = PlanJoins(preset, mainPoints.Count, random);
        var main = new Course(mainPoints, GetMainFlow(preset.MainFlow, mainPoints.Count, joins), mainPath);

        // River tiles plus the land kept clear around them: other rivers stay out unless they flow in.
        var taken = new HashSet<Vector2i>();
        var alongside = new HashSet<Vector2i>();
        Stamp(taken, main, Gap);
        Stamp(alongside, main, Gap + AlongsideReach);

        var courses = new List<Course>();
        var joined = new List<(int Index, float Flow)>();
        var falls = new List<(Brook Brook, Course River)>();
        var brookTaken = new HashSet<Vector2i>();
        foreach (var (index, flow) in joins)
        {
            var tributary = FindTributary(terrain, upland, taken, alongside, brookTaken, main, index, flow, preset, random);
            if (tributary is null)
                continue;

            var course = tributary.Course;
            courses.Add(course);
            joined.Add((index, flow));
            Stamp(taken, course, Gap);
            Stamp(alongside, course, Gap + AlongsideReach);

            if (tributary.Brook is not { } brook)
                continue;

            falls.Add((brook, course));
            foreach (var tile in brook.Tiles)
            {
                ForTilesInRadius(TileCenter(tile), Gap, (near, _) => brookTaken.Add(near));
            }
        }

        // Tributaries that found no way in carry nothing into the main river.
        courses.Add(main with { Flow = GetMainFlow(preset.MainFlow, mainPoints.Count, joined) });

        // River tile -> distance from the middle of its river relative to its half-width, and its current.
        var channel = new Dictionary<Vector2i, (float Edge, Vector2 Current)>();
        // A river leaving the pool under a waterfall runs over open ground, never under a hill: the cliff it falls
        // from stands on the rock there.
        var fromFalls = falls.Select(fall => fall.River).ToHashSet(ReferenceEqualityComparer.Instance);
        foreach (var course in courses)
        {
            Carve(course, mainland, channel, fromFalls.Contains(course) ? upland!.Covered : null);
        }

        foreach (var (brook, river) in falls)
        {
            CarvePool(brook, river, mainland, upland!.Covered, channel);
        }

        // Water never touches the city: tiles beside it stay land, walled off below by the bank.
        foreach (var tile in channel.Keys.ToList())
        {
            foreach (var side in Sides)
            {
                if (context.Region.Contains(tile + side))
                    continue;

                channel.Remove(tile);
                break;
            }
        }

        // Bits cut off from the rest, e.g. where a river running out over the edge crossed a cove onto a headland.
        DropDetached(channel);

        if (channel.Count == 0)
            return;

        // A brook whose river didn't make it to its foot would pour onto dry ground, and one over a river running
        // under its hill would have nothing to stand on: they are left out.
        var waterfalls = falls
            .Where(fall => channel.ContainsKey(fall.Brook.Foot) && !fall.Brook.Tiles.Any(channel.ContainsKey))
            .Select(fall => fall.Brook)
            .ToList();

        info.Preset = preset.Id;
        info.MainLength = mainPoints.Count;
        info.PlannedTributaries = joins.Count;
        info.Tributaries = joined.Count;
        info.WaterTiles = channel.Count;
        info.Waterfalls = waterfalls.Count;

        var water = entMan.System<CEWaterSystem>();
        var bedTile = new Tile(context.TileDefManager[BedTile].TileId);
        var bankTile = new Tile(context.TileDefManager[BankTile].TileId);

        CutGround(context, ground, channel.Keys);
        LayBed(context, bed, channel.Keys, bedTile);
        BuildBanks(context, bed, channel, bankTile);

        var currents = new Dictionary<Vector2i, Vector2>(channel.Count);
        foreach (var (tile, (_, current)) in channel)
        {
            currents[tile] = current;
        }

        foreach (var (tile, current) in SmoothCurrents(currents))
        {
            water.SetRiver(bed, tile, CEWaterSystem.MaxMass, current);
        }

        if (waterfalls.Count > 0)
            LayBrooks(context, water, hills!.Value, waterfalls);

        var seconds = stopwatch.Elapsed.TotalSeconds;
        log.Info($"Rivers '{preset.Id}': main river of {mainPoints.Count} tiles, {joined.Count} of {joins.Count} " +
                 $"tributaries, {waterfalls.Count} rising as brooks on the hills, {channel.Count} water tiles, " +
                 $"in {seconds:0.00}s.");
    }

    private CERiverPreset PickPreset(IRobustRandom random)
    {
        var total = Presets.Sum(preset => Math.Max(preset.Weight, 0f));
        var roll = random.NextFloat() * total;
        foreach (var preset in Presets)
        {
            roll -= Math.Max(preset.Weight, 0f);
            if (roll <= 0f)
                return preset;
        }

        return Presets[^1];
    }

    #region Land

    /// <summary>
    /// Floor tiles of the ground level the region allows touching, away from the city.
    /// </summary>
    private HashSet<Vector2i> GetLand(CEProceduralGenerationContext context, Entity<MapGridComponent> ground)
    {
        var land = new HashSet<Vector2i>();
        var tiles = context.Map.GetAllTilesEnumerator(ground, ground.Comp);
        while (tiles.MoveNext(out var tileRef))
        {
            var tile = tileRef.Value.GridIndices;
            if (context.Region.Contains(tile) && !NearCity(context, tile))
                land.Add(tile);
        }

        return land;
    }

    private bool NearCity(CEProceduralGenerationContext context, Vector2i tile)
    {
        for (var x = -CityMargin; x <= CityMargin; x++)
        {
            for (var y = -CityMargin; y <= CityMargin; y++)
            {
                if (!context.Region.Contains(tile + new Vector2i(x, y)))
                    return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Keeps only the biggest connected piece of the channel: one river system.
    /// </summary>
    private static void DropDetached(Dictionary<Vector2i, (float Edge, Vector2 Current)> channel)
    {
        var system = GetLargestPart(channel.Keys.ToHashSet());
        foreach (var tile in channel.Keys.ToList())
        {
            if (!system.Contains(tile))
                channel.Remove(tile);
        }
    }

    private static HashSet<Vector2i> GetLargestPart(HashSet<Vector2i> land)
    {
        var largest = new HashSet<Vector2i>();
        var visited = new HashSet<Vector2i>();
        var frontier = new Queue<Vector2i>();

        foreach (var start in land)
        {
            if (!visited.Add(start))
                continue;

            var part = new HashSet<Vector2i> { start };
            frontier.Enqueue(start);
            while (frontier.TryDequeue(out var tile))
            {
                foreach (var side in Sides)
                {
                    var next = tile + side;
                    if (!land.Contains(next) || !visited.Add(next))
                        continue;

                    part.Add(next);
                    frontier.Enqueue(next);
                }
            }

            if (part.Count > largest.Count)
                largest = part;
        }

        return largest;
    }

    /// <summary>
    /// Steps from every land tile to the shore: the edge of the ground over the void.
    /// </summary>
    private static Dictionary<Vector2i, int> GetShoreDistance(
        CEProceduralGenerationContext context,
        Entity<MapGridComponent> ground,
        HashSet<Vector2i> land)
    {
        var shore = new List<Vector2i>();
        foreach (var tile in land)
        {
            foreach (var side in Sides)
            {
                if (HasFloor(context, ground, tile + side))
                    continue;

                shore.Add(tile);
                break;
            }
        }

        return Spread(land, shore, int.MaxValue);
    }

    /// <summary>
    /// Land tiles near the foot of a hill: rivers rise in the hills.
    /// </summary>
    private static HashSet<Vector2i> GetHillFoot(
        CEProceduralGenerationContext context,
        Entity<MapGridComponent>? hills,
        HashSet<Vector2i> land)
    {
        if (hills is not { } hill)
            return new HashSet<Vector2i>();

        var underHills = land.Where(tile => HasFloor(context, hill, tile)).ToList();
        var foot = new HashSet<Vector2i>();
        foreach (var (tile, distance) in Spread(land, underHills, HillFootReach))
        {
            if (distance > 0)
                foot.Add(tile);
        }

        return foot;
    }

    /// <summary>
    /// Steps over the land from the nearest start tile, up to <paramref name="reach"/>.
    /// </summary>
    private static Dictionary<Vector2i, int> Spread(HashSet<Vector2i> land, List<Vector2i> starts, int reach)
    {
        var distances = new Dictionary<Vector2i, int>();
        var frontier = new Queue<Vector2i>();
        foreach (var tile in starts)
        {
            distances[tile] = 0;
            frontier.Enqueue(tile);
        }

        while (frontier.TryDequeue(out var tile))
        {
            var distance = distances[tile];
            if (distance >= reach)
                continue;

            foreach (var side in Sides)
            {
                var next = tile + side;
                if (!land.Contains(next) || distances.ContainsKey(next))
                    continue;

                distances[next] = distance + 1;
                frontier.Enqueue(next);
            }
        }

        return distances;
    }

    /// <summary>
    /// Cost of a river running through each tile: winding by noise, dearer under hills and through rock.
    /// </summary>
    private Dictionary<Vector2i, float> GetCosts(
        CEProceduralGenerationContext context,
        Entity<MapGridComponent> ground,
        Entity<MapGridComponent>? hills,
        HashSet<Vector2i> land)
    {
        var entMan = context.EntityManager;
        var costs = new Dictionary<Vector2i, float>(land.Count);
        foreach (var tile in land)
        {
            var noise = (MeanderNoise.GetNoise(tile.X, tile.Y) + 1f) / 2f;
            var cost = 1f + MeanderCost * noise * noise;

            if (hills is { } hill && HasFloor(context, hill, tile))
                cost += HillCost;

            if (IsRock(context, ground, tile))
                cost += RockCost;

            costs[tile] = cost;
        }

        return costs;
    }

    /// <summary>
    /// A wall (rock, as wildlands go) stands on the tile.
    /// </summary>
    private static bool IsRock(CEProceduralGenerationContext context, Entity<MapGridComponent> level, Vector2i tile)
    {
        var anchored = context.Map.GetAnchoredEntitiesEnumerator(level, level.Comp, tile);
        while (anchored.MoveNext(out var uid))
        {
            if (context.EntityManager.TryGetComponent<AirtightComponent>(uid, out var airtight) && airtight.AirBlocked)
                return true;
        }

        return false;
    }

    /// <summary>
    /// The hilltops open to the sky on the level above the ground, for brooks to run over.
    /// </summary>
    private Upland? GetUpland(
        CEProceduralGenerationContext context,
        Entity<MapGridComponent>? hills,
        Entity<MapGridComponent>? peaks,
        HashSet<Vector2i> land)
    {
        if (hills is not { } hill)
            return null;

        var tops = new HashSet<Vector2i>();
        var covered = new HashSet<Vector2i>();
        var tiles = context.Map.GetAllTilesEnumerator(hill, hill.Comp);
        while (tiles.MoveNext(out var tileRef))
        {
            var tile = tileRef.Value.GridIndices;
            covered.Add(tile);
            if (!context.Region.Contains(tile) || NearCity(context, tile))
                continue;

            // Under a higher hill a brook would run through a tunnel.
            if (peaks is { } peak && HasFloor(context, peak, tile))
                continue;

            tops.Add(tile);
        }

        var costs = new Dictionary<Vector2i, float>();
        var lips = new List<(Vector2i Lip, Vector2i Direction)>();
        var springs = new List<Vector2i>();
        foreach (var tile in tops)
        {
            var open = 0;
            var direction = Vector2i.Zero;
            var higher = false;
            foreach (var side in Sides)
            {
                var next = tile + side;
                if (!HasFloor(context, hill, next))
                {
                    open++;
                    direction = side;
                    continue;
                }

                if (peaks is { } peak && HasFloor(context, peak, next) || IsRock(context, hill, next))
                    higher = true;
            }

            var rock = IsRock(context, hill, tile);
            if (open == 0)
            {
                var noise = (MeanderNoise.GetNoise(tile.X, tile.Y) + 1f) / 2f;
                costs[tile] = 1f + MeanderCost * noise * noise + (rock ? RockCost : 0f);

                // Springs come out where the ground rises higher still: under a higher hill or a rock face.
                if (higher && !rock)
                    springs.Add(tile);
            }
            // The edge of a cliff with ground below it, straight ahead: a brook can fall from here.
            else if (open == 1 && land.Contains(tile + direction))
            {
                lips.Add((tile, direction));
            }
        }

        var highFoot = Spread(costs.Keys.ToHashSet(), springs, HillFootReach).Keys.ToHashSet();
        return new Upland(hill, costs, lips, highFoot, covered);
    }

    #endregion

    #region Courses

    /// <summary>
    /// The main river, across the island from edge to edge: its mouth is the shore farthest along
    /// <paramref name="direction"/>, its source the shore farthest the other way that the mouth can be reached from.
    /// </summary>
    private List<Vector2i>? FindMainRiver(Terrain terrain, Vector2 direction)
    {
        var mouth = GetFarthest(terrain.Land, terrain.Center, direction);
        var previous = Search(terrain, null, null, mouth, null, out _);
        var source = GetFarthest(previous.Keys, terrain.Center, -direction);
        if (source == mouth)
            return null;

        // The search ran from the mouth, so following it back from the source leads downstream.
        return FollowBack(previous, source);
    }

    /// <summary>
    /// A tributary flowing into the main river near its point <paramref name="joinIndex"/>, from upstream of the
    /// confluence or beside it, staying clear of every river already there. Big ones come in from the edge of the
    /// island; small ones fall from a brook on the hills, or rise from a spring on the plain if no hill offers a way.
    /// </summary>
    private Tributary? FindTributary(
        Terrain terrain,
        Upland? upland,
        HashSet<Vector2i> taken,
        HashSet<Vector2i> alongside,
        HashSet<Vector2i> brookTaken,
        Course main,
        int joinIndex,
        float flow,
        CERiverPreset preset,
        IRobustRandom random)
    {
        var points = main.Points;
        var join = points[joinIndex];
        var tangent = GetTangent(points, joinIndex);

        // Where a tributary may rise: the right distance from the confluence, and not downstream of it, since water
        // doesn't run back up the valley to join its river.
        bool CanRise(Vector2i tile)
        {
            if (taken.Contains(tile))
                return false;

            var offset = TileCenter(tile) - join;
            var distance = offset.Length();
            if (distance < preset.TributaryLength.Min || distance > preset.TributaryLength.Max)
                return false;

            return Vector2.Dot(offset / distance, tangent) <= 0.2f;
        }

        var fromEdge = flow > SmallRiverFlow;
        if (!fromEdge && upland != null)
        {
            var sites = new List<(Vector2i Lip, Vector2i Direction, float Score)>();
            foreach (var (lip, direction) in upland.Lips)
            {
                if (CanRise(lip + direction))
                    sites.Add((lip, direction, random.NextFloat()));
            }

            sites.Sort((a, b) => b.Score.CompareTo(a.Score));
            var routes = 0;
            foreach (var (lip, direction, _) in sites.Take(WaterfallAttempts))
            {
                var brook = FindBrook(upland, brookTaken, lip, direction, random);
                if (brook is null)
                    continue;

                // The river leaves its pool over open ground and never runs under a hill (see Apply).
                var foot = lip + direction;
                var blocked = new HashSet<Vector2i>(taken);
                blocked.UnionWith(upland.Covered);

                var river = Route(terrain, blocked, alongside, main, joinIndex, foot, false);
                if (river != null)
                    return new Tributary(river with { Flow = Filled(river.Points.Count, flow) }, new Brook(brook, direction, foot, flow));

                if (++routes >= TributaryAttempts * 2)
                    break;
            }
        }

        // Big rivers come in from the edge of the island, small ones without a hill rise inland.
        var springs = new List<(Vector2i Tile, float Score)>();
        foreach (var tile in terrain.Land)
        {
            var shoreDistance = terrain.ShoreDistance.GetValueOrDefault(tile);
            if (fromEdge ? shoreDistance != 0 : shoreDistance < SpringShoreDistance)
                continue;

            if (!CanRise(tile))
                continue;

            var score = random.NextFloat() + (terrain.HillFoot.Contains(tile) ? HillSpringBonus : 0f);
            springs.Add((tile, score));
        }

        springs.Sort((a, b) => b.Score.CompareTo(a.Score));
        foreach (var (spring, _) in springs.Take(TributaryAttempts))
        {
            var river = Route(terrain, taken, alongside, main, joinIndex, spring, fromEdge);
            if (river != null)
                return new Tributary(river with { Flow = Filled(river.Points.Count, flow) }, null);
        }

        return null;
    }

    private static float[] Filled(int length, float flow)
    {
        var flows = new float[length];
        Array.Fill(flows, flow);
        return flows;
    }

    /// <summary>
    /// The course of a tributary from its spring to the main river: over the land up to the clear strip around the
    /// main river, then straight in a little downstream, so it meets the main river at a sharp angle pointing
    /// downstream. A river from the edge of the island runs out over it at its start.
    /// </summary>
    private Course? Route(
        Terrain terrain,
        HashSet<Vector2i> taken,
        HashSet<Vector2i> alongside,
        Course main,
        int joinIndex,
        Vector2i spring,
        bool fromEdge)
    {
        var points = main.Points;
        var join = points[joinIndex];
        var mainRadius = GetWidth(main.Flow[joinIndex], join) / 2f;
        var reach = mainRadius + Gap + 2.5f;
        var entry = points[Math.Min(points.Count - 1, joinIndex + (int) MathF.Ceiling(mainRadius + Gap))];

        var previous = Search(terrain, taken, alongside, spring,
            tile => Vector2.Distance(TileCenter(tile), join) <= reach,
            out var end);
        if (end is not { } reached)
            return null;

        var path = FollowBack(previous, reached);
        path.Reverse();

        var course = path.Select(TileCenter).ToList();
        AddLine(course, entry);
        course = SmoothCourse(course);
        if (fromEdge)
            ExtendEnds(course, true, false);

        return new Course(course, Array.Empty<float>(), path);
    }

    /// <summary>
    /// A brook over the hilltop to the <paramref name="lip"/> of a cliff, from a spring <see cref="BrookLength"/>
    /// tiles away, best at the foot of higher ground. Its last two tiles run straight over the edge.
    /// </summary>
    private List<Vector2i>? FindBrook(
        Upland upland,
        HashSet<Vector2i> brookTaken,
        Vector2i lip,
        Vector2i direction,
        IRobustRandom random)
    {
        var inner = lip - direction;
        if (!upland.Costs.ContainsKey(inner) || brookTaken.Contains(inner) || brookTaken.Contains(lip))
            return null;

        var distances = new Dictionary<Vector2i, float> { [inner] = 0f };
        var steps = new Dictionary<Vector2i, int> { [inner] = 1 };
        var previous = new Dictionary<Vector2i, Vector2i> { [inner] = inner };
        var queue = new PriorityQueue<Vector2i, float>();
        queue.Enqueue(inner, 0f);

        Vector2i? spring = null;
        var bestScore = float.MinValue;
        while (queue.TryDequeue(out var tile, out var distance))
        {
            if (distance > distances[tile])
                continue;

            // Steps counted with the lip.
            var length = steps[tile] + 1;
            if (length >= BrookLength.Min)
            {
                var score = random.NextFloat() + (upland.HighFoot.Contains(tile) ? HillSpringBonus : 0f);
                if (score > bestScore)
                {
                    bestScore = score;
                    spring = tile;
                }
            }

            if (length >= BrookLength.Max)
                continue;

            foreach (var side in Sides)
            {
                var next = tile + side;
                if (next == lip || brookTaken.Contains(next) || !upland.Costs.TryGetValue(next, out var cost))
                    continue;

                var nextDistance = distance + cost;
                if (distances.TryGetValue(next, out var known) && known <= nextDistance)
                    continue;

                distances[next] = nextDistance;
                steps[next] = steps[tile] + 1;
                previous[next] = tile;
                queue.Enqueue(next, nextDistance);
            }
        }

        if (spring is not { } start)
            return null;

        // From the spring down to the tile before the lip, then over the lip.
        var path = FollowBack(previous, start);
        path.Add(lip);
        return path;
    }

    /// <summary>
    /// Dijkstra over the land from <paramref name="start"/>, avoiding <paramref name="blocked"/> and paying extra in
    /// <paramref name="alongside"/>, until a tile passes <paramref name="goal"/> (or over all of it with no goal).
    /// Returns each reached tile's previous step.
    /// </summary>
    private Dictionary<Vector2i, Vector2i> Search(
        Terrain terrain,
        HashSet<Vector2i>? blocked,
        HashSet<Vector2i>? alongside,
        Vector2i start,
        Func<Vector2i, bool>? goal,
        out Vector2i? reached)
    {
        reached = null;
        var distances = new Dictionary<Vector2i, float> { [start] = 0f };
        var previous = new Dictionary<Vector2i, Vector2i> { [start] = start };
        var queue = new PriorityQueue<Vector2i, float>();
        queue.Enqueue(start, 0f);

        while (queue.TryDequeue(out var tile, out var distance))
        {
            if (distance > distances[tile])
                continue;

            if (goal != null && goal(tile))
            {
                reached = tile;
                return previous;
            }

            foreach (var side in Sides)
            {
                var next = tile + side;
                if (!terrain.Costs.TryGetValue(next, out var cost) || blocked != null && blocked.Contains(next))
                    continue;

                if (alongside != null && alongside.Contains(next))
                    cost += AlongsideCost;

                var nextDistance = distance + cost;
                if (distances.TryGetValue(next, out var known) && known <= nextDistance)
                    continue;

                distances[next] = nextDistance;
                previous[next] = tile;
                queue.Enqueue(next, nextDistance);
            }
        }

        return previous;
    }

    /// <summary>
    /// The path from <paramref name="tile"/> back to the search's start.
    /// </summary>
    private static List<Vector2i> FollowBack(Dictionary<Vector2i, Vector2i> previous, Vector2i tile)
    {
        var path = new List<Vector2i> { tile };
        while (previous.TryGetValue(path[^1], out var step) && step != path[^1])
        {
            path.Add(step);
        }

        return path;
    }

    /// <summary>
    /// Carries the course on straight past its first and/or last point, far enough that the whole width of the river
    /// runs out over the edge of the island there. Only land gets carved, so nothing spills into the void.
    /// </summary>
    private void ExtendEnds(List<Vector2> course, bool start, bool end)
    {
        if (course.Count < 2)
            return;

        var length = (int) MathF.Ceiling(MaxWidth / 2f) + 2;
        var reach = Math.Min(TangentReach, course.Count - 1);

        if (end)
        {
            var direction = Vector2.Normalize(course[^1] - course[^(reach + 1)]);
            var last = course[^1];
            for (var i = 1; i <= length; i++)
            {
                course.Add(last + direction * i);
            }
        }

        if (start)
        {
            var direction = Vector2.Normalize(course[0] - course[reach]);
            var first = course[0];
            var extension = new List<Vector2>(length);
            for (var i = length; i >= 1; i--)
            {
                extension.Add(first + direction * i);
            }

            course.InsertRange(0, extension);
        }
    }

    private static void AddLine(List<Vector2> course, Vector2 to)
    {
        var from = course[^1];
        var steps = (int) MathF.Ceiling(Vector2.Distance(from, to));
        for (var i = 1; i <= steps; i++)
        {
            course.Add(Vector2.Lerp(from, to, i / (float) steps));
        }
    }

    private static Vector2i GetFarthest(IEnumerable<Vector2i> tiles, Vector2i center, Vector2 direction)
    {
        var best = default(Vector2i);
        var bestDot = float.MinValue;
        foreach (var tile in tiles)
        {
            var offset = tile - center;
            var dot = offset.X * direction.X + offset.Y * direction.Y;
            if (dot <= bestDot)
                continue;

            bestDot = dot;
            best = tile;
        }

        return best;
    }

    /// <summary>
    /// Course points where tributaries join the main river, in order, with the water each brings.
    /// </summary>
    private static List<(int Index, float Flow)> PlanJoins(CERiverPreset preset, int length, IRobustRandom random)
    {
        var count = random.Next((int) preset.Tributaries.Min, (int) preset.Tributaries.Max + 1);
        var joins = new List<(int Index, float Flow)>();
        for (var attempt = 0; attempt < count * 10 && joins.Count < count; attempt++)
        {
            var index = (int) (random.NextFloat(preset.JoinAt.Min, preset.JoinAt.Max) * (length - 1));
            if (joins.Any(other => Math.Abs(other.Index - index) < MinJoinSpacing))
                continue;

            joins.Add((index, random.NextFloat(preset.TributaryFlow.Min, preset.TributaryFlow.Max)));
        }

        joins.Sort((a, b) => a.Index.CompareTo(b.Index));
        return joins;
    }

    /// <summary>
    /// Water the main river carries at each point: its own, plus every tributary that has joined above it, taken in
    /// over <see cref="JoinRamp"/> points below the confluence.
    /// </summary>
    private static float[] GetMainFlow(float ownFlow, int length, List<(int Index, float Flow)> joins)
    {
        var flows = new float[length];
        for (var i = 0; i < length; i++)
        {
            flows[i] = ownFlow;
            foreach (var (index, flow) in joins)
            {
                flows[i] += flow * Math.Clamp((i - index) / (float) JoinRamp, 0f, 1f);
            }
        }

        return flows;
    }

    /// <summary>
    /// Tile centers of a course with the grid's corners rounded off. The window narrows towards the ends, so the
    /// ends stay where they are instead of being pulled inwards (off the edge of the island, onto the main river).
    /// </summary>
    private static List<Vector2> SmoothCourse(List<Vector2> points)
    {
        for (var pass = 0; pass < SmoothPasses; pass++)
        {
            var smoothed = new List<Vector2>(points.Count);
            for (var i = 0; i < points.Count; i++)
            {
                var radius = Math.Min(SmoothRadius, Math.Min(i, points.Count - 1 - i));
                var from = i - radius;
                var to = i + radius;
                var sum = Vector2.Zero;
                for (var j = from; j <= to; j++)
                {
                    sum += points[j];
                }

                smoothed.Add(sum / (to - from + 1));
            }

            points = smoothed;
        }

        return points;
    }

    #endregion

    #region Channel

    /// <summary>
    /// Width of a river carrying the given water at the given point: grows with the square root of the water.
    /// </summary>
    private float GetWidth(float flow, Vector2 point)
    {
        var noise = (WidthNoise.GetNoise(point.X, point.Y) + 1f) / 2f;
        var width = WidthPerFlow * MathF.Sqrt(flow) * (0.85f + 0.3f * noise);
        return Math.Clamp(width, MinWidth, MaxWidth);
    }

    private static Vector2 GetTangent(List<Vector2> points, int index)
    {
        var tangent = points[Math.Min(points.Count - 1, index + TangentReach)] - points[Math.Max(0, index - TangentReach)];
        return tangent.LengthSquared() < 0.0001f ? Vector2.Zero : Vector2.Normalize(tangent);
    }

    /// <summary>
    /// Marks the river's tiles and <paramref name="margin"/> tiles of land around them as taken.
    /// </summary>
    private void Stamp(HashSet<Vector2i> taken, Course course, float margin)
    {
        for (var i = 0; i < course.Points.Count; i++)
        {
            var point = course.Points[i];
            var radius = GetWidth(course.Flow[i], point) / 2f + margin;
            ForTilesInRadius(point, radius, (tile, _) => taken.Add(tile));
        }
    }

    /// <summary>
    /// Adds the land tiles within the river's width around its course, each flowing along the course at its nearest
    /// point. Where two rivers meet, the nearer course decides. Tiles in <paramref name="keepOut"/> stay land.
    /// </summary>
    private void Carve(
        Course course,
        HashSet<Vector2i> land,
        Dictionary<Vector2i, (float Edge, Vector2 Current)> channel,
        HashSet<Vector2i>? keepOut = null)
    {
        for (var i = 0; i < course.Points.Count; i++)
        {
            var point = course.Points[i];
            var tangent = GetTangent(course.Points, i);
            if (tangent == Vector2.Zero)
                continue;

            var flow = course.Flow[i];
            var radius = GetWidth(flow, point) / 2f;
            var speed = Speed * MathF.Pow(flow, 0.1f);

            ForTilesInRadius(point, radius, (tile, distance) =>
            {
                if (!land.Contains(tile) || keepOut != null && keepOut.Contains(tile))
                    return;

                var edge = distance / radius;
                if (channel.TryGetValue(tile, out var existing) && existing.Edge <= edge)
                    return;

                // Fastest in the middle, half as fast at the banks.
                channel[tile] = (edge, tangent * speed * (1f - 0.5f * edge * edge));
            });
        }

        if (course.Spine is not { } spine)
            return;

        // The path itself, where the smoothed course strayed from it, as a strip of bank water.
        foreach (var tile in spine)
        {
            if (channel.ContainsKey(tile) || !land.Contains(tile) || keepOut != null && keepOut.Contains(tile))
                continue;

            var nearest = 0;
            var nearestDistance = float.MaxValue;
            for (var i = 0; i < course.Points.Count; i++)
            {
                var distance = Vector2.DistanceSquared(course.Points[i], TileCenter(tile));
                if (distance >= nearestDistance)
                    continue;

                nearest = i;
                nearestDistance = distance;
            }

            var speed = Speed * MathF.Pow(course.Flow[nearest], 0.1f);
            channel[tile] = (1f, GetTangent(course.Points, nearest) * speed * 0.5f);
        }
    }

    /// <summary>
    /// The pool a waterfall wears out at its foot: round, a little wider than its river, out from the cliff. Its water
    /// swirls more than it flows.
    /// </summary>
    private void CarvePool(
        Brook brook,
        Course river,
        HashSet<Vector2i> land,
        HashSet<Vector2i> covered,
        Dictionary<Vector2i, (float Edge, Vector2 Current)> channel)
    {
        var center = TileCenter(brook.Foot) + new Vector2(brook.Direction.X, brook.Direction.Y) * 0.5f;
        var radius = GetWidth(brook.Flow, center) / 2f + PoolMargin;
        var current = GetTangent(river.Points, 0) * Speed * MathF.Pow(brook.Flow, 0.1f) * PoolCurrent;

        ForTilesInRadius(center, radius, (tile, distance) =>
        {
            // Not under the cliff: the hill stands there.
            if (!land.Contains(tile) || covered.Contains(tile))
                return;

            var edge = distance / radius;
            if (channel.TryGetValue(tile, out var existing) && existing.Edge <= edge)
                return;

            channel[tile] = (edge, current * (1f - 0.5f * edge * edge));
        });
    }

    /// <summary>
    /// Lays the brooks on the hills: a stony bed and shallow river water running along it, straight over the edge of
    /// the cliff at the end, where it falls into the pool below.
    /// </summary>
    private void LayBrooks(
        CEProceduralGenerationContext context,
        CEWaterSystem water,
        Entity<MapGridComponent> hills,
        List<Brook> brooks)
    {
        var mass = Math.Clamp(BrookDepth, 1, CEWaterChunk.MaxDepth) / (float) CEWaterChunk.MaxDepth;
        var bed = new Tile(context.TileDefManager[BrookTile].TileId);

        foreach (var brook in brooks)
        {
            LayBed(context, hills, brook.Tiles, bed);

            var points = SmoothCourse(brook.Tiles.Select(TileCenter).ToList());
            var currents = new Dictionary<Vector2i, Vector2>(brook.Tiles.Count);
            for (var i = 0; i < brook.Tiles.Count; i++)
            {
                currents[brook.Tiles[i]] = GetTangent(points, i) * BrookSpeed;
            }

            currents[brook.Tiles[^1]] = new Vector2(brook.Direction.X, brook.Direction.Y) * BrookSpeed;

            foreach (var (tile, current) in SmoothCurrents(currents))
            {
                water.SetRiver(hills, tile, mass, current);
            }
        }
    }

    private static void ForTilesInRadius(Vector2 point, float radius, Action<Vector2i, float> action)
    {
        var reach = (int) MathF.Ceiling(radius);
        var center = new Vector2i((int) MathF.Floor(point.X), (int) MathF.Floor(point.Y));
        for (var x = -reach; x <= reach; x++)
        {
            for (var y = -reach; y <= reach; y++)
            {
                var tile = center + new Vector2i(x, y);
                var distance = Vector2.Distance(TileCenter(tile), point);
                if (distance <= radius)
                    action(tile, distance);
            }
        }
    }

    /// <summary>
    /// Opens the channel in the ground: clears what stands there and removes the floor.
    /// </summary>
    private static void CutGround(CEProceduralGenerationContext context, Entity<MapGridComponent> ground, IEnumerable<Vector2i> channel)
    {
        var changes = new List<(Vector2i, Tile)>();
        foreach (var tile in channel)
        {
            ClearAnchored(context, ground, tile);
            changes.Add((tile, Tile.Empty));
        }

        context.Map.SetTiles(ground, ground.Comp, changes);
    }

    private static void LayBed(
        CEProceduralGenerationContext context,
        Entity<MapGridComponent> bed,
        IEnumerable<Vector2i> channel,
        Tile floor)
    {
        var changes = new List<(Vector2i, Tile)>();
        foreach (var tile in channel)
        {
            ClearAnchored(context, bed, tile);
            changes.Add((tile, floor));
        }

        context.Map.SetTiles(bed, bed.Comp, changes);
    }

    /// <summary>
    /// The current of every river tile, blended with its neighbours' a few times: no sudden change where a tributary
    /// meets the main river, where the river bends, or between two tiles taking their current from different points of
    /// the course.
    /// </summary>
    private Dictionary<Vector2i, Vector2> SmoothCurrents(Dictionary<Vector2i, Vector2> currents)
    {
        for (var pass = 0; pass < CurrentSmoothPasses; pass++)
        {
            var smoothed = new Dictionary<Vector2i, Vector2>(currents.Count);
            foreach (var (tile, current) in currents)
            {
                // The average of the tile and its sides: a pass never overshoots.
                var sum = current;
                var weight = 1f;
                foreach (var side in Sides)
                {
                    if (!currents.TryGetValue(tile + side, out var next))
                        continue;

                    sum += next;
                    weight += 1f;
                }

                smoothed[tile] = sum / weight;
            }

            currents = smoothed;
        }

        return currents;
    }

    /// <summary>
    /// <see cref="BankThickness"/> layers of <see cref="BankWall"/> around the channel, replacing whatever was there.
    /// </summary>
    private void BuildBanks(
        CEProceduralGenerationContext context,
        Entity<MapGridComponent> bed,
        Dictionary<Vector2i, (float Edge, Vector2 Current)> channel,
        Tile floor)
    {
        var banks = new HashSet<Vector2i>();
        var layer = new List<Vector2i>(channel.Keys);
        for (var i = 0; i < BankThickness; i++)
        {
            var next = new List<Vector2i>();
            foreach (var tile in layer)
            {
                foreach (var side in Sides)
                {
                    var bank = tile + side;
                    if (!channel.ContainsKey(bank) && context.Region.Contains(bank) && banks.Add(bank))
                        next.Add(bank);
                }
            }

            layer = next;
        }

        foreach (var tile in banks)
        {
            if (!HasFloor(context, bed, tile))
                context.Map.SetTile(bed, bed.Comp, tile, floor);

            ClearAnchored(context, bed, tile);
            context.EntityManager.SpawnEntity(BankWall, context.Map.GridTileToLocal(bed, bed.Comp, tile));
        }
    }

    private static void ClearAnchored(CEProceduralGenerationContext context, Entity<MapGridComponent> level, Vector2i tile)
    {
        var toDelete = new List<EntityUid>();
        var anchored = context.Map.GetAnchoredEntitiesEnumerator(level, level.Comp, tile);
        while (anchored.MoveNext(out var uid))
        {
            toDelete.Add(uid.Value);
        }

        foreach (var uid in toDelete)
        {
            context.EntityManager.DeleteEntity(uid);
        }
    }

    #endregion

    private static Vector2 TileCenter(Vector2i tile)
    {
        return new Vector2(tile.X + 0.5f, tile.Y + 0.5f);
    }

    private static bool HasFloor(CEProceduralGenerationContext context, Entity<MapGridComponent> level, Vector2i tile)
    {
        return context.Map.TryGetTileRef(level, level.Comp, tile, out var tileRef) && !tileRef.Tile.IsEmpty;
    }

    private static FastNoiseLite CreateNoise(float frequency, int octaves)
    {
        var noise = new FastNoiseLite();
        noise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
        noise.SetFractalType(FastNoiseLite.FractalType.FBm);
        noise.SetFrequency(frequency);
        noise.SetFractalOctaves(octaves);
        return noise;
    }
}

/// <summary>
/// The shape of a river system cut by <see cref="Rivers"/>. Water amounts are in units: a river carrying 1 unit is
/// <see cref="Rivers.WidthPerFlow"/> tiles wide, and four times the water makes it twice as wide.
/// </summary>
[DataDefinition]
public sealed partial class CERiverPreset
{
    /// <summary>
    /// Name for the server log.
    /// </summary>
    [DataField]
    public string Id = string.Empty;

    [DataField]
    public float Weight = 1f;

    /// <summary>
    /// Water the main river carries from its spring, before any tributary joins it.
    /// </summary>
    [DataField]
    public float MainFlow = 4f;

    /// <summary>
    /// How many tributaries flow into the main river.
    /// </summary>
    [DataField]
    public MinMax Tributaries = new(0, 0);

    /// <summary>
    /// Water each tributary carries.
    /// </summary>
    [DataField]
    public MinMax TributaryFlow = new(1, 1);

    /// <summary>
    /// Where along the main river tributaries join it: 0 is its spring, 1 its mouth.
    /// </summary>
    [DataField]
    public MinMax JoinAt = new(0.2f, 0.8f);

    /// <summary>
    /// How far a tributary's spring lies from its confluence, in tiles.
    /// </summary>
    [DataField]
    public MinMax TributaryLength = new(25, 80);
}
