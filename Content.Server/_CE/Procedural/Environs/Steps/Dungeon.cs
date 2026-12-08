using Content.Server._CE.Procedural.Environs.Buffer;
using Content.Server._CE.Procedural.Environs.Dungeons;
using Content.Shared._CE.Procedural;
using Content.Shared.Destructible.Thresholds;
using Content.Shared.Maps;
using Content.Shared.Tag;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._CE.Procedural.Environs.Steps;

/// <summary>
/// One dungeon of every room tagged <see cref="RoomTag"/>. Its entrance is a building whose floor 1 stands on
/// <see cref="EntranceLevel"/>; the dungeon floors go down from there. Walls, corridors and doors are generated.
/// </summary>
public sealed partial class Dungeon : CEEnvironsStep
{
    private const int LayoutAttempts = 40;
    private const int SpotAttempts = 300;
    private const int Apron = 2;
    private const int Approach = 3;
    private const float BearingSpread = 22f;

    private static readonly ISawmill Sawmill = Logger.GetSawmill("ce.environs");

    [DataField(required: true)]
    public ProtoId<TagPrototype> RoomTag;

    /// <summary>
    /// Distance of the entrance from the center, in tiles.
    /// </summary>
    [DataField(required: true)]
    public MinMax Distance;

    /// <summary>
    /// Direction from the center to the entrance in degrees, counter-clockwise from east; random if not set.
    /// </summary>
    [DataField]
    public float? Bearing;

    /// <summary>
    /// Z-level of the ground the entrance stands on.
    /// </summary>
    [DataField]
    public int EntranceLevel;

    /// <summary>
    /// Floors of the dungeon, each one level below the previous.
    /// </summary>
    [DataField]
    public int Floors = 1;

    /// <summary>
    /// Common rooms per floor, the heart and treasuries are picked from among them.
    /// </summary>
    [DataField]
    public MinMax Rooms = new(6, 8);

    /// <summary>
    /// Extra connections per floor.
    /// </summary>
    [DataField]
    public MinMax Loops = new(1, 2);

    /// <summary>
    /// Outer walls from the shallowest to the deepest.
    /// </summary>
    [DataField(required: true)]
    public List<EntProtoId> Walls = new();

    [DataField(required: true)]
    public ProtoId<ContentTileDefinition> WallTile;

    [DataField(required: true)]
    public ProtoId<ContentTileDefinition> CorridorTile;

    [DataField(required: true)]
    public EntProtoId Door;

    protected override CEEnvironsPhase DefaultPhase => CEEnvironsPhase.Dungeon;

    protected override void Apply(CEEnvironsContext context)
    {
        var random = context.CreateRandom();
        var variants = new List<CEDungeonRoomVariant>();
        var entrances = new List<CEDungeonRoomVariant>();
        foreach (var room in GetRooms(context.Prototype))
        {
            if (!context.Dungeon.TryReadRoom(room, out var floors))
                continue;

            for (var rotation = 0; rotation < 4; rotation++)
            {
                var variant = new CEDungeonRoomVariant(room, floors, rotation);
                if (room.RoomType != CEDungeonGraph.Entrance)
                    variants.Add(variant);
                else if (room.Height > 1 && floors[1].Passways.Count > 0)
                    entrances.Add(variant);
            }
        }

        if (entrances.Count == 0)
        {
            Sawmill.Error($"{nameof(Dungeon)} has no entrance room tagged {RoomTag} with a passway on its floor 1.");
            return;
        }

        var layouts = 0;
        for (var attempt = 0; attempt < LayoutAttempts; attempt++)
        {
            if (CEDungeonGraph.Grow(random.Pick(entrances), Floors, Rooms, Loops, random) is not { } graph)
                continue;

            if (CEDungeonLayout.TryBuild(graph, variants, EntranceLevel, context.Prototype, random) is not { } layout)
                continue;

            layouts++;
            var walls = GetWalls(layout);
            if (FindSpot(context, layout, walls, random) is not { } offset)
                continue;

            Build(context, layout, walls, offset, random);
            return;
        }

        Sawmill.Error($"{nameof(Dungeon)} was not generated: {layouts} of {LayoutAttempts} layouts were built " +
                      "and none of them fit the map.");
    }

    private List<CEDungeonRoom3DPrototype> GetRooms(IPrototypeManager prototype)
    {
        var rooms = new List<CEDungeonRoom3DPrototype>();
        foreach (var room in prototype.EnumeratePrototypes<CEDungeonRoom3DPrototype>())
        {
            if (room.Tags.Contains(RoomTag))
                rooms.Add(room);
        }

        // Enumeration order isn't stable and generation has to repeat for a seed.
        rooms.Sort((a, b) => string.CompareOrdinal(a.ID, b.ID));
        return rooms;
    }

    /// <summary>
    /// Everything around the underground rooms and corridors, with the depth of the deepest thing it encloses.
    /// </summary>
    private Dictionary<(int Z, Vector2i Tile), float> GetWalls(CEDungeonLayout layout)
    {
        var interior = new Dictionary<(int Z, Vector2i Tile), float>(layout.Corridors);
        foreach (var node in layout.Graph.Nodes)
        {
            for (var floor = 0; floor < node.Variant!.Floors.Length; floor++)
            {
                foreach (var cell in node.Variant.Floors[floor].Cells)
                {
                    interior[(node.BaseZ + floor, node.Min + cell)] = node.Depth;
                }
            }
        }

        var walls = new Dictionary<(int Z, Vector2i Tile), float>();
        foreach (var ((z, tile), depth) in interior)
        {
            // Floors from the ground up are drawn with their own walls.
            if (z >= EntranceLevel)
                continue;

            for (var x = -1; x <= 1; x++)
            {
                for (var y = -1; y <= 1; y++)
                {
                    var key = (z, tile + new Vector2i(x, y));
                    if (!interior.ContainsKey(key))
                        walls[key] = MathF.Max(depth, walls.GetValueOrDefault(key));
                }
            }
        }

        return walls;
    }

    /// <summary>
    /// Offset that puts the whole dungeon outside the city and on land, preferring the least rock around the building.
    /// </summary>
    private Vector2i? FindSpot(
        CEEnvironsContext context,
        CEDungeonLayout layout,
        Dictionary<(int Z, Vector2i Tile), float> walls,
        IRobustRandom random)
    {
        var cells = new List<(int Z, Vector2i Tile)>(walls.Keys);
        cells.AddRange(layout.Corridors.Keys);
        foreach (var node in layout.Graph.Nodes)
        {
            for (var floor = 0; floor < node.Variant!.Floors.Length; floor++)
            {
                foreach (var cell in node.Variant.Floors[floor].Cells)
                {
                    cells.Add((node.BaseZ + floor, node.Min + cell));
                }
            }
        }

        var entrance = layout.Graph.Nodes[0];
        var middle = entrance.Min + entrance.Variant!.Size / 2;
        var approach = GetApproach(entrance);

        Vector2i? best = null;
        var bestRock = int.MaxValue;
        for (var attempt = 0; attempt < SpotAttempts && bestRock > 0; attempt++)
        {
            var bearing = Bearing is { } set
                ? set + (random.NextFloat() * 2f - 1f) * BearingSpread
                : random.NextFloat() * 360f;
            var distance = Distance.Next(random);
            var radians = bearing * MathF.PI / 180f;
            var spot = context.Center + new Vector2i(
                (int) MathF.Round(MathF.Cos(radians) * distance),
                (int) MathF.Round(MathF.Sin(radians) * distance));
            var offset = spot - middle;

            if (!Fits(context.Buffer, cells, offset) || !Fits(context.Buffer, approach, offset))
                continue;

            var rock = CountRock(context.Buffer, entrance, offset);
            if (rock >= bestRock)
                continue;

            best = offset;
            bestRock = rock;
        }

        return best;
    }

    private bool Fits(CEEnvironsBuffer buffer, List<(int Z, Vector2i Tile)> cells, Vector2i offset)
    {
        foreach (var (z, tile) in cells)
        {
            var i = buffer.Index(tile + offset);
            if (i < 0 || buffer.City[i] || buffer.GetLevel(z) is not { } level)
                return false;

            if (level.Zones[i] is CEEnvironsZone.Room or CEEnvironsZone.Corridor)
                return false;

            // Above the ground the building may stand in the air.
            if (z <= EntranceLevel && !level.Land(i))
                return false;
        }

        return true;
    }

    private int CountRock(CEEnvironsBuffer buffer, CEDungeonNode entrance, Vector2i offset)
    {
        var count = 0;
        var size = entrance.Variant!.Size;
        for (var z = EntranceLevel; z < entrance.BaseZ + entrance.Variant.Room.Height; z++)
        {
            if (buffer.GetLevel(z) is not { } level)
                continue;

            for (var x = -Apron; x < size.X + Apron; x++)
            {
                for (var y = -Apron; y < size.Y + Apron; y++)
                {
                    var i = buffer.Index(entrance.Min + offset + new Vector2i(x, y));
                    if (i >= 0 && level.Rock(i))
                        count++;
                }
            }
        }

        return count;
    }

    /// <summary>
    /// Ground tiles leading away from the entrance's street passways.
    /// </summary>
    private List<(int Z, Vector2i Tile)> GetApproach(CEDungeonNode entrance)
    {
        var result = new List<(int Z, Vector2i Tile)>();
        foreach (var passway in entrance.Variant!.Floors[1].Passways)
        {
            for (var step = 1; step <= Approach; step++)
            {
                result.Add((EntranceLevel, entrance.Min + passway.Tile + passway.Direction * step));
            }
        }

        return result;
    }

    private void Build(
        CEEnvironsContext context,
        CEDungeonLayout layout,
        Dictionary<(int Z, Vector2i Tile), float> walls,
        Vector2i offset,
        IRobustRandom random)
    {
        var buffer = context.Buffer;
        var entrance = layout.Graph.Nodes[0];
        ClearApron(buffer, entrance, offset);

        foreach (var node in layout.Graph.Nodes)
        {
            var variant = node.Variant!;
            context.Dungeon.TryStampRoom(buffer, variant.Room, node.BaseZ, node.Min + variant.Anchor + offset, variant.Rotation);
        }

        foreach (var (z, tile) in layout.Corridors.Keys)
        {
            var level = buffer.GetLevel(z)!;
            var i = buffer.Index(tile + offset);
            level.Clear(i);
            level.SetTile(i, context.GetTile(CorridorTile, random));
            level.Zones[i] = CEEnvironsZone.Corridor;
        }

        foreach (var ((z, tile), direction) in layout.Doors)
        {
            var door = new CEEnvironsEntity(Door, Angle.FromWorldVec(direction));
            buffer.GetLevel(z)!.AddExtra(buffer.Index(tile + offset), door);
        }

        foreach (var ((z, tile), depth) in walls)
        {
            var level = buffer.GetLevel(z)!;
            var i = buffer.Index(tile + offset);
            level.Clear(i);
            level.SetTile(i, context.GetTile(WallTile, random));
            level.SetEntity(i, Walls[Math.Min((int) (depth * Walls.Count), Walls.Count - 1)]);
            level.Zones[i] = CEEnvironsZone.Corridor;
        }

        var approach = GetApproach(entrance);
        foreach (var (z, tile) in approach)
        {
            var level = buffer.GetLevel(z)!;
            var i = buffer.Index(tile + offset);
            level.Clear(i);
            level.Zones[i] = CEEnvironsZone.Road;
        }

        // The farthest tile in front of the middle passway.
        var end = approach[approach.Count / Approach / 2 * Approach + Approach - 1];
        buffer.Entrances.Add((end.Z, end.Tile + offset));

        Sawmill.Info($"Dungeon of {layout.Graph.Nodes.Count} rooms generated, entrance at " +
                     $"{entrance.Min + entrance.Variant!.Size / 2 + offset} on level {EntranceLevel}.");
    }

    /// <summary>
    /// Removes whatever grows or stands on the ground right around the building.
    /// </summary>
    private void ClearApron(CEEnvironsBuffer buffer, CEDungeonNode entrance, Vector2i offset)
    {
        if (buffer.GetLevel(EntranceLevel) is not { } level)
            return;

        var size = entrance.Variant!.Size;
        for (var x = -Apron; x < size.X + Apron; x++)
        {
            for (var y = -Apron; y < size.Y + Apron; y++)
            {
                var i = buffer.Index(entrance.Min + offset + new Vector2i(x, y));
                if (i < 0 || level.InCity(i))
                    continue;

                level.Clear(i);
                level.Zones[i] = CEEnvironsZone.Pad;
            }
        }
    }
}
