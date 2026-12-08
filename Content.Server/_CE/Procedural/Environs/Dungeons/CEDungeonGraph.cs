using Content.Shared._CE.Procedural;
using Content.Shared.Destructible.Thresholds;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._CE.Procedural.Environs.Dungeons;

/// <summary>
/// Which rooms a dungeon has and which are joined, on an abstract grid, floor by floor going down from the entrance.
/// </summary>
public sealed class CEDungeonGraph
{
    public static readonly ProtoId<CERoomTypePrototype> Entrance = "Entrance";
    public static readonly ProtoId<CERoomTypePrototype> Stairs = "Stairs";
    public static readonly ProtoId<CERoomTypePrototype> Common = "Common";
    public static readonly ProtoId<CERoomTypePrototype> Treasure = "Treasure";
    public static readonly ProtoId<CERoomTypePrototype> Heart = "Heart";

    private static readonly Vector2i[] Directions = { new(1, 0), new(-1, 0), new(0, 1), new(0, -1) };

    public readonly List<CEDungeonNode> Nodes = new();
    public readonly List<CEDungeonEdge> Edges = new();

    /// <summary>
    /// Grows the graph. The entrance only gets neighbours on the sides where <paramref name="entrance"/> has a passway.
    /// </summary>
    public static CEDungeonGraph? Grow(CEDungeonRoomVariant entrance, int floors, MinMax rooms, MinMax loops, IRobustRandom random)
    {
        var graph = new CEDungeonGraph();
        var start = graph.Add(Entrance, Vector2i.Zero, 0, null);
        start.Variant = entrance;

        var far = start;
        for (var floor = 0; floor < floors; floor++)
        {
            for (var left = rooms.Next(random); left > 0; left--)
            {
                var spots = graph.GetSpots(floor, floor, far);
                if (spots.Count == 0)
                    break;

                // Leaning towards the far end makes long limbs, so depth has somewhere to grow.
                var spot = spots[(int) (MathF.Pow(random.NextFloat(), 1.8f) * spots.Count)];
                graph.Link(spot.Parent, graph.Add(Common, spot.Position, floor, spot.Parent), floor, false);
            }

            if (floor + 1 >= floors)
                break;

            var down = graph.GetSpots(floor, floor + 1, far);
            if (down.Count == 0)
                return null;

            far = graph.Add(Stairs, down[0].Position, floor, down[0].Parent);
            graph.Link(down[0].Parent, far, floor, false);
        }

        graph.AddLoops(floors, loops, random);
        graph.MeasureDepth();
        return graph.AssignSpecial(floors, random) ? graph : null;
    }

    private CEDungeonNode Add(ProtoId<CERoomTypePrototype> type, Vector2i position, int floor, CEDungeonNode? parent)
    {
        var node = new CEDungeonNode(Nodes.Count, type, position, floor, parent);
        Nodes.Add(node);
        return node;
    }

    private void Link(CEDungeonNode a, CEDungeonNode b, int floor, bool loop)
    {
        Edges.Add(new CEDungeonEdge(a, b, floor, loop));
    }

    private CEDungeonNode? At(Vector2i position, int floor)
    {
        foreach (var node in Nodes)
        {
            if (node.Position == position && node.OnFloor(floor))
                return node;
        }

        return null;
    }

    /// <summary>
    /// Free cells next to a room of the floor, farthest from <paramref name="from"/> first.
    /// </summary>
    private List<(CEDungeonNode Parent, Vector2i Position)> GetSpots(int floor, int alsoFree, CEDungeonNode from)
    {
        var spots = new List<(CEDungeonNode Parent, Vector2i Position)>();
        foreach (var parent in Nodes)
        {
            if (!parent.OnFloor(floor))
                continue;

            foreach (var direction in Directions)
            {
                if (parent.Type == Entrance && !parent.Variant!.HasPassway(0, direction))
                    continue;

                var position = parent.Position + direction;
                if (At(position, floor) != null || At(position, alsoFree) != null)
                    continue;

                // Prefer branches over clumps.
                var neighbours = 0;
                foreach (var side in Directions)
                {
                    if (At(position + side, floor) != null)
                        neighbours++;
                }

                if (neighbours <= 1)
                    spots.Add((parent, position));
            }
        }

        spots.Sort((a, b) => Distance(b.Position, from.Position).CompareTo(Distance(a.Position, from.Position)));
        return spots;
    }

    private static int Distance(Vector2i a, Vector2i b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);

    private void AddLoops(int floors, MinMax loops, IRobustRandom random)
    {
        for (var floor = 0; floor < floors; floor++)
        {
            var pairs = new List<(CEDungeonNode A, CEDungeonNode B)>();
            foreach (var a in Nodes)
            {
                if (a.Type != Common || a.Floor != floor)
                    continue;

                foreach (var direction in new[] { Directions[0], Directions[2] })
                {
                    if (At(a.Position + direction, floor) is { } b && b.Type == Common && !Linked(a, b))
                        pairs.Add((a, b));
                }
            }

            random.Shuffle(pairs);
            var count = Math.Min(loops.Next(random), pairs.Count);
            for (var i = 0; i < count; i++)
            {
                Link(pairs[i].A, pairs[i].B, floor, true);
            }
        }
    }

    private bool Linked(CEDungeonNode a, CEDungeonNode b)
    {
        foreach (var edge in Edges)
        {
            if (edge.A == a && edge.B == b || edge.A == b && edge.B == a)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Soft depth: steps from the entrance through the graph, scaled to 0..1.
    /// </summary>
    private void MeasureDepth()
    {
        var steps = new int[Nodes.Count];
        Array.Fill(steps, -1);
        steps[0] = 0;
        var max = 1;

        var queue = new Queue<CEDungeonNode>();
        queue.Enqueue(Nodes[0]);
        while (queue.TryDequeue(out var node))
        {
            foreach (var edge in Edges)
            {
                var next = edge.A == node ? edge.B : edge.B == node ? edge.A : null;
                if (next == null || steps[next.Index] >= 0)
                    continue;

                steps[next.Index] = steps[node.Index] + 1;
                max = Math.Max(max, steps[next.Index]);
                queue.Enqueue(next);
            }
        }

        foreach (var node in Nodes)
        {
            node.Depth = (float) steps[node.Index] / max;
        }
    }

    /// <summary>
    /// The deepest room of the last floor is the heart, half of the other dead ends hold treasure.
    /// </summary>
    private bool AssignSpecial(int floors, IRobustRandom random)
    {
        CEDungeonNode? heart = null;
        foreach (var node in Nodes)
        {
            if (node.Type == Common && node.Floor == floors - 1 && (heart == null || node.Depth > heart.Depth))
                heart = node;
        }

        if (heart == null)
            return false;

        heart.Type = Heart;

        var ends = new List<CEDungeonNode>();
        foreach (var node in Nodes)
        {
            if (node.Type != Common)
                continue;

            var links = 0;
            foreach (var edge in Edges)
            {
                if (edge.A == node || edge.B == node)
                    links++;
            }

            if (links == 1)
                ends.Add(node);
        }

        random.Shuffle(ends);
        for (var i = 0; i < (ends.Count + 1) / 2; i++)
        {
            ends[i].Type = Treasure;
        }

        return true;
    }
}

public sealed class CEDungeonNode(int index, ProtoId<CERoomTypePrototype> type, Vector2i position, int floor, CEDungeonNode? parent)
{
    public readonly int Index = index;
    public ProtoId<CERoomTypePrototype> Type = type;

    /// <summary>
    /// Cell of the abstract grid, not tiles.
    /// </summary>
    public readonly Vector2i Position = position;

    /// <summary>
    /// Dungeon floor, 0 being the highest; stairs also take the one below.
    /// </summary>
    public readonly int Floor = floor;

    public readonly CEDungeonNode? Parent = parent;
    public float Depth;

    public CEDungeonRoomVariant? Variant;

    /// <summary>
    /// Bottom-left tile of the room in layout space.
    /// </summary>
    public Vector2i Min;

    /// <summary>
    /// Z-level the room's floor 0 lands on.
    /// </summary>
    public int BaseZ;

    public bool OnFloor(int floor) => Floor == floor || Type == CEDungeonGraph.Stairs && Floor + 1 == floor;
}

public readonly record struct CEDungeonEdge(CEDungeonNode A, CEDungeonNode B, int Floor, bool Loop);
