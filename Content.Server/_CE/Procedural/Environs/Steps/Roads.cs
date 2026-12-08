using Content.Server._CE.Procedural.Environs.Buffer;
using Content.Shared.Destructible.Thresholds;
using Content.Shared.Maps;
using Robust.Shared.Noise;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._CE.Procedural.Environs.Steps;

/// <summary>
/// Paths from the edges of the city to the places and dungeon entrances. One cheapest-path search runs over all the
/// step's levels at once: existing road is cheap, so paths share a trunk and fork, and a ledge is climbed by a ramp.
/// </summary>
public sealed partial class Roads : CEEnvironsStep
{
    private static readonly ISawmill Sawmill = Logger.GetSawmill("ce.environs");

    private const float RoadCost = 0.35f;
    private const float NewRampCost = 9f;

    private static readonly Vector2i[] Directions = { new(1, 0), new(-1, 0), new(0, 1), new(0, -1) };
    private static readonly Vector2i[] Narrow = { new(0, 0) };
    private static readonly Vector2i[] Wide = { new(0, 0), new(1, 0), new(0, 1), new(1, 1) };

    [DataField(required: true)]
    public ProtoId<ContentTileDefinition> Tile;

    /// <summary>
    /// Stairs cut into ledges.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Ramp;

    /// <summary>
    /// Makes some ground cheaper than other, and the bends uneven.
    /// </summary>
    [DataField(required: true)]
    public FastNoiseLite Noise = new();

    /// <summary>
    /// Roads closer to the center than this are two tiles wide.
    /// </summary>
    [DataField]
    public float WideUntil;

    [DataField]
    public EntProtoId? Lamp;

    /// <summary>
    /// Road tiles between lamps.
    /// </summary>
    [DataField]
    public int LampEvery = 9;

    /// <summary>
    /// Lamps stand only this close to the center.
    /// </summary>
    [DataField]
    public float LampUntil;

    /// <summary>
    /// Extra paths between neighbouring places, so there is more than one way home.
    /// </summary>
    [DataField]
    public MinMax Loops = new(0, 0);

    /// <summary>
    /// How far bends push the road sideways, in tiles; 0 leaves it straight.
    /// </summary>
    [DataField]
    public float Meander = 5f;

    /// <summary>
    /// Length of one bend, in tiles.
    /// </summary>
    [DataField]
    public float Bend = 26f;

    /// <summary>
    /// Extra cost of digging through a tile of rock.
    /// </summary>
    [DataField]
    public float Tunnel = 25f;

    protected override CEEnvironsPhase DefaultPhase => CEEnvironsPhase.Paths;

    private readonly record struct Node(CEEnvironsLevel Level, int Cell);

    private sealed class Network
    {
        /// <summary>
        /// Cells the road runs through, without the widening.
        /// </summary>
        public readonly List<Node> Road = new();

        public readonly HashSet<Node> OnRoad = new();

        /// <summary>
        /// Foot of every ramp and the cell one level up it leads to.
        /// </summary>
        public readonly Dictionary<Node, int> Ramps = new();

        public readonly List<Node> Lamps = new();
        public int LampStep;
    }

    protected override void Apply(CEEnvironsContext context)
    {
        var buffer = context.Buffer;
        var random = context.CreateRandom();
        Noise.SetSeed(context.Seed + 77);

        var gates = FindGates(context);
        if (gates.Count == 0)
        {
            Sawmill.Warning("No way out of the city, no roads.");
            return;
        }

        var targets = new List<Node>();
        foreach (var site in buffer.Sites)
        {
            if (site.Path)
                AddTarget(context, targets, site.Z, site.Tile);
        }

        foreach (var (z, tile) in buffer.Entrances)
        {
            AddTarget(context, targets, z, tile);
        }

        targets.Sort((a, b) => FromCenter(context, a.Cell).CompareTo(FromCenter(context, b.Cell)));

        var network = new Network();
        var built = 0;
        var starts = new List<Node>();
        foreach (var target in targets)
        {
            starts.Clear();
            starts.AddRange(gates);
            starts.AddRange(network.Road);
            if (Route(context, network, starts, target) is not { } path)
            {
                Sawmill.Warning($"No road to {buffer.Position(target.Cell)} on level {target.Level.Z}.");
                continue;
            }

            Pave(context, network, Bent(context, network, path, random), random);
            built++;
        }

        BuildLoops(context, network, targets, random);
        PlaceLamps(context, network);

        Sawmill.Info($"Roads to {built} of {targets.Count} places, {network.Road.Count} tiles, {network.Ramps.Count} ramps.");
    }

    private static float FromCenter(CEEnvironsContext context, int i) => (context.Buffer.Position(i) - context.Center).Length;

    private static bool InDungeon(CEEnvironsLevel level, int i) =>
        level.Zones[i] is CEEnvironsZone.Room or CEEnvironsZone.Corridor;

    /// <summary>
    /// Something a place put up on its cleared ground; roads leave it standing.
    /// </summary>
    private static bool IsFeature(CEEnvironsLevel level, int i) =>
        level.Zones[i] == CEEnvironsZone.Pad && level.Entities[i] is not null;

    private static void AddTarget(CEEnvironsContext context, List<Node> targets, int z, Vector2i tile)
    {
        var i = context.Buffer.Index(tile);
        foreach (var level in context.Levels)
        {
            if (level.Z == z && i >= 0)
                targets.Add(new Node(level, i));
        }
    }

    /// <summary>
    /// The walkable edge cell of the city that sticks out furthest to each of the four sides.
    /// </summary>
    private static List<Node> FindGates(CEEnvironsContext context)
    {
        var buffer = context.Buffer;
        var gates = new List<Node>();
        foreach (var level in context.Levels)
        {
            if (level.Z != 0)
                continue;

            var best = new int[Directions.Length];
            var scores = new int[Directions.Length];
            Array.Fill(best, -1);
            Array.Fill(scores, int.MinValue);

            var neighbours = new List<int>();
            for (var i = 0; i < buffer.Count; i++)
            {
                if (!level.InCity(i) || !level.Walkable(i))
                    continue;

                buffer.GetNeighbours(i, neighbours);
                if (!neighbours.Exists(n => !buffer.City[n]))
                    continue;

                var local = buffer.Position(i) - context.Center;
                for (var d = 0; d < Directions.Length; d++)
                {
                    var side = Directions[d];
                    var outward = local.X * side.X + local.Y * side.Y;
                    var aside = Math.Abs(local.X * side.Y) + Math.Abs(local.Y * side.X);
                    var score = outward * 10000 - aside;
                    if (score <= scores[d])
                        continue;

                    best[d] = i;
                    scores[d] = score;
                }
            }

            foreach (var cell in best)
            {
                var gate = new Node(level, cell);
                if (cell >= 0 && !gates.Contains(gate))
                    gates.Add(gate);
            }
        }

        return gates;
    }

    private float Cost(CEEnvironsContext context, CEEnvironsLevel level, int i)
    {
        if (!level.Land(i) || InDungeon(level, i))
            return float.PositiveInfinity;

        if (level.InCity(i))
            return level.Z == 0 && level.Walkable(i) ? 1f : float.PositiveInfinity;

        if (level.Zones[i] == CEEnvironsZone.Road)
            return RoadCost;

        var tile = context.Buffer.Position(i);
        var cost = 1f + 2.5f * (Noise.GetNoise(tile.X, tile.Y) + 1f);
        if (level.Rock(i))
            cost += Tunnel;
        else if (!level.Walkable(i))
            cost += 6f;
        else if (level.HasEntities(i))
            cost += 1.5f;

        return cost;
    }

    /// <summary>
    /// Whether stairs at <paramref name="foot"/> can lead up onto <paramref name="ledge"/>: rock beside the foot, open
    /// floor on top of that rock and air above the foot.
    /// </summary>
    private static bool CanRamp(CEEnvironsLevel low, CEEnvironsLevel high, int foot, int ledge)
    {
        return !low.InCity(foot)
               && !high.InCity(ledge)
               && low.Land(foot)
               && !low.Extras.ContainsKey(foot)
               && !InDungeon(low, foot)
               && low.Rock(ledge)
               && !InDungeon(low, ledge)
               && high.Empty(foot)
               && high.Land(ledge)
               && !high.Rock(ledge)
               && !InDungeon(high, ledge);
    }

    private List<Node>? Route(CEEnvironsContext context, Network network, List<Node> starts, Node goal)
    {
        var buffer = context.Buffer;
        var levels = context.Levels;
        var count = buffer.Count;
        var total = count * levels.Count;

        var best = new float[total];
        var previous = new int[total];
        var closed = new bool[total];
        Array.Fill(best, float.PositiveInfinity);
        Array.Fill(previous, -1);

        var indices = new Dictionary<CEEnvironsLevel, int>();
        for (var l = 0; l < levels.Count; l++)
        {
            indices[levels[l]] = l;
        }

        var goalId = indices[goal.Level] * count + goal.Cell;
        var goalTile = buffer.Position(goal.Cell);
        var queue = new PriorityQueue<int, float>();

        float Estimate(Vector2i tile) => (Math.Abs(tile.X - goalTile.X) + Math.Abs(tile.Y - goalTile.Y)) * RoadCost;

        void Relax(int from, int to, float value, Vector2i tile)
        {
            if (value >= best[to])
                return;

            best[to] = value;
            previous[to] = from;
            queue.Enqueue(to, value + Estimate(tile));
        }

        foreach (var start in starts)
        {
            var id = indices[start.Level] * count + start.Cell;
            best[id] = 0f;
            queue.Enqueue(id, Estimate(buffer.Position(start.Cell)));
        }

        while (queue.TryDequeue(out var id, out _))
        {
            if (id == goalId)
                break;

            if (closed[id])
                continue;

            closed[id] = true;
            var l = id / count;
            var i = id % count;
            var level = levels[l];
            var tile = buffer.Position(i);

            foreach (var direction in Directions)
            {
                var nextTile = tile + direction;
                var j = buffer.Index(nextTile);
                if (j < 0)
                    continue;

                var cost = Cost(context, level, j);
                if (!float.IsPositiveInfinity(cost))
                    Relax(id, l * count + j, best[id] + cost, nextTile);

                // Up: the ramp stands here and leads onto the neighbour one level higher.
                if (l + 1 < levels.Count && levels[l + 1].Z == level.Z + 1)
                {
                    if (network.Ramps.TryGetValue(new Node(level, i), out var ledge))
                    {
                        if (ledge == j)
                            Relax(id, (l + 1) * count + j, best[id] + 1f, nextTile);
                    }
                    else if (CanRamp(level, levels[l + 1], i, j))
                    {
                        Relax(id, (l + 1) * count + j, best[id] + NewRampCost, nextTile);
                    }
                }

                // Down: the ramp stands on the neighbour one level lower and leads back here.
                if (l > 0 && levels[l - 1].Z == level.Z - 1)
                {
                    var down = levels[l - 1];
                    if (network.Ramps.TryGetValue(new Node(down, j), out var ledge))
                    {
                        if (ledge == i)
                            Relax(id, (l - 1) * count + j, best[id] + 1f, nextTile);
                    }
                    else if (down.Walkable(j) && CanRamp(down, level, j, i))
                    {
                        Relax(id, (l - 1) * count + j, best[id] + NewRampCost, nextTile);
                    }
                }
            }
        }

        if (float.IsPositiveInfinity(best[goalId]))
            return null;

        var path = new List<Node>();
        for (var id = goalId; id != -1; id = previous[id])
        {
            path.Add(new Node(levels[id / count], id % count));
        }

        path.Reverse();
        return path;
    }

    /// <summary>
    /// The cheapest path is nearly straight, so it is bent into a snake afterwards, one level at a time.
    /// </summary>
    private List<Node> Bent(CEEnvironsContext context, Network network, List<Node> path, IRobustRandom random)
    {
        if (Meander <= 0f)
            return path;

        var result = new List<Node>();
        var run = new List<int>();
        for (var start = 0; start < path.Count;)
        {
            var level = path[start].Level;
            run.Clear();
            var end = start;
            while (end < path.Count && path[end].Level == level)
            {
                run.Add(path[end].Cell);
                end++;
            }

            foreach (var cell in BendRun(context, network, level, run, random))
            {
                result.Add(new Node(level, cell));
            }

            start = end;
        }

        return result;
    }

    /// <summary>
    /// Pushes every cell sideways by a wave. Where the push would land in rock, a building or off the ground, it is
    /// halved until it fits. The ends and the already paved cells stay put.
    /// </summary>
    private List<int> BendRun(CEEnvironsContext context, Network network, CEEnvironsLevel level, List<int> run, IRobustRandom random)
    {
        var buffer = context.Buffer;
        var last = run.Count - 1;
        var phase = random.NextFloat() * MathF.Tau;
        var noiseRow = random.Next(10000);

        var offsetX = new float[run.Count];
        var offsetY = new float[run.Count];
        for (var k = 0; k <= last; k++)
        {
            if (network.OnRoad.Contains(new Node(level, run[k])))
                continue;

            var along = buffer.Position(run[Math.Min(last, k + 8)]) - buffer.Position(run[Math.Max(0, k - 8)]);
            var length = along.Length;
            if (length <= 0f)
                continue;

            var taper = MathF.Min(1f, MathF.Min(k / 7f, (last - k) / 7f));
            var wave = MathF.Sin(k * MathF.Tau / Bend + phase) + Noise.GetNoise(k, noiseRow) * 0.8f;
            var push = wave * Meander * taper;
            offsetX[k] = -along.Y / length * push;
            offsetY[k] = along.X / length * push;
        }

        Vector2i At(int k)
        {
            var tile = buffer.Position(run[k]);
            var bent = tile + new Vector2i((int) MathF.Round(offsetX[k]), (int) MathF.Round(offsetY[k]));
            return buffer.Index(bent) < 0 ? tile : bent;
        }

        bool Free(int i)
        {
            return level.Land(i)
                   && !level.InCity(i)
                   && !level.Rock(i)
                   && !level.Extras.ContainsKey(i)
                   && !InDungeon(level, i);
        }

        const int rounds = 5;
        var line = new List<int>();
        for (var round = 0; round < rounds; round++)
        {
            var bad = false;
            for (var k = 1; k <= last; k++)
            {
                line.Clear();
                AddLine(buffer, At(k - 1), At(k), line);
                var own = run[k];
                if (line.TrueForAll(i => i == own || Free(i)))
                    continue;

                bad = true;
                var scale = round < 3 ? 0.5f : 0f;
                for (var n = Math.Max(0, k - 3); n <= Math.Min(last, k + 2); n++)
                {
                    offsetX[n] *= scale;
                    offsetY[n] *= scale;
                }
            }

            if (!bad)
                break;

            if (round == rounds - 1)
                return new List<int>(run);
        }

        var cells = new List<int> { buffer.Index(At(0)) };
        for (var k = 1; k <= last; k++)
        {
            AddLine(buffer, At(k - 1), At(k), cells);
        }

        return cells;
    }

    /// <summary>
    /// Cells of a four-way line, without its first cell.
    /// </summary>
    private static void AddLine(CEEnvironsBuffer buffer, Vector2i from, Vector2i to, List<int> cells)
    {
        var tile = from;
        while (tile != to)
        {
            var delta = to - tile;
            tile += Math.Abs(delta.X) >= Math.Abs(delta.Y)
                ? new Vector2i(Math.Sign(delta.X), 0)
                : new Vector2i(0, Math.Sign(delta.Y));

            cells.Add(buffer.Index(tile));
        }
    }

    private void Pave(CEEnvironsContext context, Network network, List<Node> path, IRobustRandom random)
    {
        var buffer = context.Buffer;
        for (var k = 0; k < path.Count; k++)
        {
            var node = path[k];
            var (level, i) = node;

            if (k + 1 < path.Count && path[k + 1].Level != level)
            {
                var next = path[k + 1];
                var (low, high) = next.Level.Z > level.Z ? (node, next) : (next, node);
                AddRamp(context, network, low, high.Cell);
            }

            if (level.InCity(i) || InDungeon(level, i) || !network.OnRoad.Add(node))
                continue;

            network.Road.Add(node);

            var tile = buffer.Position(i);
            foreach (var offset in FromCenter(context, i) < WideUntil ? Wide : Narrow)
            {
                var j = buffer.Index(tile + offset);
                if (j < 0 || !level.Land(j) || level.InCity(j) || level.Extras.ContainsKey(j) || InDungeon(level, j))
                    continue;

                // Only the path itself digs, widening leaves the rock.
                if (j != i && level.Rock(j) || IsFeature(level, j))
                    continue;

                level.Clear(j);
                level.SetTile(j, context.GetTile(Tile, random));
                level.Zones[j] = CEEnvironsZone.Road;
            }

            if (!IsFeature(level, i))
                level.Zones[i] = CEEnvironsZone.Road;

            // Trees and boulders step back from the road, so it reads from afar.
            foreach (var direction in Directions)
            {
                var j = buffer.Index(tile + direction);
                if (j < 0 || level.InCity(j) || InDungeon(level, j) || IsFeature(level, j))
                    continue;

                if (level.Entities[j] is { } entity && buffer.GetInfo(entity) is { Solid: true, Rock: false })
                    level.SetEntity(j, null);
            }

            if (Lamp is not null && ++network.LampStep % LampEvery == 0 && FromCenter(context, i) < LampUntil)
                network.Lamps.Add(node);
        }
    }

    private void AddRamp(CEEnvironsContext context, Network network, Node foot, int ledge)
    {
        if (!network.Ramps.TryAdd(foot, ledge))
            return;

        var climb = context.Buffer.Position(ledge) - context.Buffer.Position(foot.Cell);

        // Stairs face down the slope: unrotated they climb north.
        foot.Level.Clear(foot.Cell);
        foot.Level.AddExtra(foot.Cell, new CEEnvironsEntity(Ramp, Angle.FromWorldVec(-climb)));
        foot.Level.Zones[foot.Cell] = CEEnvironsZone.Road;
    }

    private void BuildLoops(CEEnvironsContext context, Network network, List<Node> targets, IRobustRandom random)
    {
        var pairs = new List<(Node From, Node To, float Distance)>();
        for (var a = 0; a < targets.Count; a++)
        {
            for (var b = a + 1; b < targets.Count; b++)
            {
                var distance = (context.Buffer.Position(targets[a].Cell) - context.Buffer.Position(targets[b].Cell)).Length;
                pairs.Add((targets[a], targets[b], distance));
            }
        }

        pairs.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        if (pairs.Count > 6)
            pairs.RemoveRange(6, pairs.Count - 6);

        random.Shuffle(pairs);

        var loops = Loops.Next(random);
        var starts = new List<Node>();
        foreach (var (from, to, _) in pairs)
        {
            if (loops <= 0)
                break;

            starts.Clear();
            starts.Add(from);
            if (Route(context, network, starts, to) is not { } path)
                continue;

            Pave(context, network, Bent(context, network, path, random), random);
            loops--;
        }
    }

    private void PlaceLamps(CEEnvironsContext context, Network network)
    {
        if (Lamp is not { } lamp)
            return;

        foreach (var (level, i) in network.Lamps)
        {
            var tile = context.Buffer.Position(i);
            foreach (var direction in Directions)
            {
                var j = context.Buffer.Index(tile + direction);
                if (j < 0 || level.InCity(j) || level.Zones[j] == CEEnvironsZone.Road)
                    continue;

                if (!level.Walkable(j) || level.HasEntities(j))
                    continue;

                level.SetEntity(j, lamp);
                break;
            }
        }
    }
}
