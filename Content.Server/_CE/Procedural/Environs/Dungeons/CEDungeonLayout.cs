using Content.Shared._CE.Procedural;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._CE.Procedural.Environs.Dungeons;

/// <summary>
/// A <see cref="CEDungeonGraph"/> turned into tiles, still unplaced: rooms are chosen, packed and joined around the
/// layout's own origin.
/// </summary>
public sealed class CEDungeonLayout
{
    /// <summary>
    /// Gap between rooms joined widely: one shared wall.
    /// </summary>
    private const int WideGap = 1;

    /// <summary>
    /// Least gap otherwise: a wall of each room and a free tile for corridors to turn in.
    /// </summary>
    private const int NarrowGap = 3;

    private const int MaxPush = 40;
    private const int RouteMargin = 6;

    private static readonly Vector2i[] Directions = { new(1, 0), new(-1, 0), new(0, 1), new(0, -1) };

    public readonly CEDungeonGraph Graph;
    public readonly int EntranceLevel;

    /// <summary>
    /// Corridor and wide opening tiles of each z-level, with their soft depth.
    /// </summary>
    public readonly Dictionary<(int Z, Vector2i Tile), float> Corridors = new();

    /// <summary>
    /// Door tiles with the direction each door faces.
    /// </summary>
    public readonly Dictionary<(int Z, Vector2i Tile), Vector2i> Doors = new();

    private readonly IPrototypeManager _proto;

    private CEDungeonLayout(CEDungeonGraph graph, int entranceLevel, IPrototypeManager proto)
    {
        Graph = graph;
        EntranceLevel = entranceLevel;
        _proto = proto;
    }

    public static CEDungeonLayout? TryBuild(
        CEDungeonGraph graph,
        List<CEDungeonRoomVariant> variants,
        int entranceLevel,
        IPrototypeManager proto,
        IRobustRandom random)
    {
        var layout = new CEDungeonLayout(graph, entranceLevel, proto);
        return layout.PickRooms(variants, random) && layout.Pack(random) && layout.Join() ? layout : null;
    }

    private int FloorLevel(int floor) => EntranceLevel - 1 - floor;

    private bool PickRooms(List<CEDungeonRoomVariant> variants, IRobustRandom random)
    {
        var fits = new List<CEDungeonRoomVariant>();
        foreach (var node in Graph.Nodes)
        {
            node.BaseZ = node.Type == CEDungeonGraph.Stairs ? FloorLevel(node.Floor + 1) : FloorLevel(node.Floor);
            if (node.Variant != null)
                continue;

            fits.Clear();
            var total = 0f;
            foreach (var variant in variants)
            {
                if (variant.Room.RoomType != node.Type || !Fits(node, variant))
                    continue;

                fits.Add(variant);
                total += variant.Room.Weight;
            }

            if (fits.Count == 0)
                return false;

            var roll = random.NextFloat() * total;
            node.Variant = fits[^1];
            foreach (var variant in fits)
            {
                roll -= variant.Room.Weight;
                if (roll > 0f)
                    continue;

                node.Variant = variant;
                break;
            }
        }

        return true;
    }

    private bool Fits(CEDungeonNode node, CEDungeonRoomVariant variant)
    {
        var height = node.Type == CEDungeonGraph.Stairs ? 2 : 1;
        if (variant.Room.Height != height)
            return false;

        foreach (var edge in Graph.Edges)
        {
            var other = edge.A == node ? edge.B : edge.B == node ? edge.A : null;
            if (other == null)
                continue;

            if (!variant.HasPassway(FloorLevel(edge.Floor) - node.BaseZ, other.Position - node.Position))
                return false;
        }

        return true;
    }

    private bool Wide(CEDungeonNode node)
    {
        return node.Variant!.Room.RoomType is { } type && _proto.Index(type).SupportsWideConnection;
    }

    private int Gap(CEDungeonNode a, CEDungeonNode b) => Wide(a) && Wide(b) ? WideGap : NarrowGap;

    /// <summary>
    /// Presses every room to its parent on the side the graph says, lining their passways up.
    /// </summary>
    private bool Pack(IRobustRandom random)
    {
        var offsets = new List<(int Offset, int Aligned, float Order)>();
        for (var n = 1; n < Graph.Nodes.Count; n++)
        {
            var node = Graph.Nodes[n];
            var parent = node.Parent!;
            var direction = node.Position - parent.Position;
            GetOffsets(parent, node, direction, FloorLevel(node.Floor), offsets, random);

            var placed = false;
            var gap = Gap(parent, node);
            for (var push = 0; push < MaxPush && !placed; push++)
            {
                // Two tiles apart would put two doors back to back.
                var distance = gap == WideGap && push > 0 ? NarrowGap + push - 1 : gap + push;
                foreach (var (offset, _, _) in offsets)
                {
                    var size = node.Variant!.Size;
                    var parentSize = parent.Variant!.Size;
                    var min = parent.Min;
                    if (direction.X != 0)
                    {
                        min.X += direction.X > 0 ? parentSize.X + distance : -size.X - distance;
                        min.Y += offset;
                    }
                    else
                    {
                        min.Y += direction.Y > 0 ? parentSize.Y + distance : -size.Y - distance;
                        min.X += offset;
                    }

                    node.Min = min;
                    if (Overlaps(node, n))
                        continue;

                    placed = true;
                    break;
                }
            }

            if (!placed)
                return false;
        }

        return true;
    }

    /// <summary>
    /// Sideways offsets that put at least one pair of facing passways in line, the most pairs first.
    /// </summary>
    private static void GetOffsets(
        CEDungeonNode parent,
        CEDungeonNode node,
        Vector2i direction,
        int z,
        List<(int Offset, int Aligned, float Order)> offsets,
        IRobustRandom random)
    {
        offsets.Clear();
        foreach (var from in parent.Variant!.Floors[z - parent.BaseZ].Passways)
        {
            if (from.Direction != direction)
                continue;

            foreach (var to in node.Variant!.Floors[z - node.BaseZ].Passways)
            {
                if (to.Direction != -direction)
                    continue;

                var offset = direction.X != 0 ? from.Tile.Y - to.Tile.Y : from.Tile.X - to.Tile.X;
                var index = offsets.FindIndex(o => o.Offset == offset);
                if (index < 0)
                    offsets.Add((offset, 1, random.NextFloat()));
                else
                    offsets[index] = (offset, offsets[index].Aligned + 1, offsets[index].Order);
            }
        }

        offsets.Sort((a, b) => a.Aligned != b.Aligned ? b.Aligned.CompareTo(a.Aligned) : a.Order.CompareTo(b.Order));
    }

    private bool Overlaps(CEDungeonNode node, int placed)
    {
        for (var i = 0; i < placed; i++)
        {
            var other = Graph.Nodes[i];
            if (node.BaseZ > other.BaseZ + other.Variant!.Room.Height - 1 ||
                other.BaseZ > node.BaseZ + node.Variant!.Room.Height - 1)
                continue;

            var gap = Gap(node, other);
            if (node.Min.X < other.Min.X + other.Variant.Size.X + gap &&
                other.Min.X < node.Min.X + node.Variant!.Size.X + gap &&
                node.Min.Y < other.Min.Y + other.Variant.Size.Y + gap &&
                other.Min.Y < node.Min.Y + node.Variant.Size.Y + gap)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Joins rooms: every lined up passway of two wide rooms is opened, others get a corridor with doors.
    /// A loop that can't be joined is dropped, a branch that can't fails the layout.
    /// </summary>
    private bool Join()
    {
        var blocked = new Dictionary<int, HashSet<Vector2i>>();
        var from = new List<Vector2i>();
        var to = new List<Vector2i>();

        foreach (var edge in Graph.Edges)
        {
            var z = FloorLevel(edge.Floor);
            var direction = edge.B.Position - edge.A.Position;
            GetExits(edge.A, z, direction, from);
            GetExits(edge.B, z, -direction, to);
            var depth = MathF.Max(edge.A.Depth, edge.B.Depth);

            if (Wide(edge.A) && Wide(edge.B))
            {
                var opened = false;
                foreach (var tile in from)
                {
                    if (!to.Contains(tile))
                        continue;

                    Corridors[(z, tile)] = depth;
                    opened = true;
                }

                if (opened)
                    continue;
            }

            if (!blocked.TryGetValue(z, out var obstacles))
                blocked[z] = obstacles = GetObstacles(z);

            if (FindPath(z, from, to, obstacles) is not { } path)
            {
                if (edge.Loop)
                    continue;

                return false;
            }

            foreach (var tile in path)
            {
                Corridors[(z, tile)] = depth;
            }

            Doors[(z, path[0])] = -direction;
            Doors[(z, path[^1])] = direction;
        }

        return true;
    }

    /// <summary>
    /// Tiles just outside the room's passways that lead in the given direction.
    /// </summary>
    private static void GetExits(CEDungeonNode node, int z, Vector2i direction, List<Vector2i> result)
    {
        result.Clear();
        foreach (var passway in node.Variant!.Floors[z - node.BaseZ].Passways)
        {
            if (passway.Direction == direction)
                result.Add(node.Min + passway.Tile + direction);
        }
    }

    /// <summary>
    /// Rooms of the level together with the ring their walls stand on.
    /// </summary>
    private HashSet<Vector2i> GetObstacles(int z)
    {
        var result = new HashSet<Vector2i>();
        foreach (var node in Graph.Nodes)
        {
            if (z < node.BaseZ || z > node.BaseZ + node.Variant!.Room.Height - 1)
                continue;

            for (var x = -1; x <= node.Variant.Size.X; x++)
            {
                for (var y = -1; y <= node.Variant.Size.Y; y++)
                {
                    result.Add(node.Min + new Vector2i(x, y));
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Cheapest path between the closest pair of exits, preferring to merge with corridors already dug.
    /// Only the two ends may stand in a wall ring.
    /// </summary>
    private List<Vector2i>? FindPath(int z, List<Vector2i> from, List<Vector2i> to, HashSet<Vector2i> obstacles)
    {
        if (from.Count == 0 || to.Count == 0)
            return null;

        var start = from[0];
        var end = to[0];
        var best = int.MaxValue;
        foreach (var a in from)
        {
            foreach (var b in to)
            {
                var distance = Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);
                if (distance >= best)
                    continue;

                best = distance;
                start = a;
                end = b;
            }
        }

        var bounds = new Box2i(
            Vector2i.ComponentMin(start, end) - new Vector2i(RouteMargin, RouteMargin),
            Vector2i.ComponentMax(start, end) + new Vector2i(RouteMargin, RouteMargin));

        var open = new PriorityQueue<Vector2i, int>();
        var costs = new Dictionary<Vector2i, int> { [start] = 0 };
        var cameFrom = new Dictionary<Vector2i, Vector2i>();
        open.Enqueue(start, 0);

        while (open.TryDequeue(out var current, out _))
        {
            if (current == end)
            {
                var path = new List<Vector2i> { end };
                while (cameFrom.TryGetValue(path[^1], out var previous))
                {
                    path.Add(previous);
                }

                path.Reverse();
                return path;
            }

            foreach (var direction in Directions)
            {
                var next = current + direction;
                if (next != end && obstacles.Contains(next))
                    continue;

                if (next.X < bounds.Left || next.X > bounds.Right || next.Y < bounds.Bottom || next.Y > bounds.Top)
                    continue;

                var cost = costs[current] + (Corridors.ContainsKey((z, next)) ? 1 : 2);
                if (costs.TryGetValue(next, out var known) && known <= cost)
                    continue;

                costs[next] = cost;
                cameFrom[next] = current;
                open.Enqueue(next, cost + Math.Abs(next.X - end.X) + Math.Abs(next.Y - end.Y));
            }
        }

        return null;
    }
}
