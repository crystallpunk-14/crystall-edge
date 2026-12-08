using Content.Server._CE.Procedural.Environs.Buffer;
using Content.Server._CE.Procedural.Environs.Masks;
using Content.Shared._CE.Procedural;
using Content.Shared.Destructible.Thresholds;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._CE.Procedural.Environs.Steps;

/// <summary>
/// Stamps rooms from <see cref="Pool"/> at random spots with a random cardinal rotation. A spot fits when the turned
/// footprint on the room's bottom level is floor in the region, passes <see cref="Mask"/> and keeps
/// <see cref="Spacing"/> from earlier rooms; running out of spots places fewer rooms.
/// </summary>
public sealed partial class Rooms : CEEnvironsStep
{
    [DataField(required: true)]
    public List<ProtoId<CEDungeonRoom3DPrototype>> Pool = new();

    [DataField]
    public MinMax Count = new(1, 1);

    [DataField]
    public int Spacing;

    [DataField]
    public bool RandomRotation = true;

    /// <summary>
    /// Checked on the bottom level against every footprint cell.
    /// </summary>
    [DataField]
    public List<CEEnvironsMask> Mask = new();

    protected override CEEnvironsPhase DefaultPhase => CEEnvironsPhase.Resources;

    protected override void Apply(CEEnvironsContext context)
    {
        if (Pool.Count == 0)
            return;

        var rooms = new List<CEDungeonRoom3DPrototype>(Pool.Count);
        foreach (var id in Pool)
        {
            rooms.Add(context.Prototype.Index(id));
        }

        var buffer = context.Buffer;
        var random = context.CreateRandom();
        var candidates = new List<(CEEnvironsLevel Level, int Cell)>();
        foreach (var level in context.Levels)
        {
            for (var i = 0; i < buffer.Count; i++)
            {
                if (level.Land(i) && context.InRegion(level, i))
                    candidates.Add((level, i));
            }
        }

        random.Shuffle(candidates);

        var count = Count.Next(random);
        var placed = 0;
        var reserved = new HashSet<Vector2i>();
        var footprint = new List<Vector2i>();

        foreach (var (level, cell) in candidates)
        {
            if (placed >= count)
                break;

            var room = random.Pick(rooms);
            if (!FitsLevels(context, level.Z, room.Height))
                continue;

            var anchor = buffer.Position(cell);
            var rotation = RandomRotation ? random.Next(4) : 0;
            GetFootprint(room.Size, anchor, rotation, footprint);
            if (!IsValid(context, level, footprint, reserved))
                continue;

            if (!context.Dungeon.TryStampRoom(buffer, room, level.Z, anchor, rotation))
                continue;

            foreach (var tile in footprint)
            {
                for (var x = -Spacing; x <= Spacing; x++)
                {
                    for (var y = -Spacing; y <= Spacing; y++)
                    {
                        reserved.Add(tile + new Vector2i(x, y));
                    }
                }
            }

            placed++;
        }
    }

    private static bool FitsLevels(CEEnvironsContext context, int z, int height)
    {
        for (var floor = 0; floor < height; floor++)
        {
            var level = context.Buffer.GetLevel(z + floor);
            if (level is null)
                return false;

            var found = false;
            foreach (var allowed in context.Levels)
            {
                if (allowed == level)
                    found = true;
            }

            if (!found)
                return false;
        }

        return true;
    }

    private bool IsValid(CEEnvironsContext context, CEEnvironsLevel level, List<Vector2i> footprint, HashSet<Vector2i> reserved)
    {
        foreach (var tile in footprint)
        {
            var i = context.Buffer.Index(tile);
            if (i < 0 || reserved.Contains(tile) || !context.InRegion(level, i) || !level.Land(i))
                return false;

            if (level.Zones[i] != CEEnvironsZone.Field || !CEEnvironsMask.PassesAll(context, level, i, Mask))
                return false;
        }

        return true;
    }

    private static void GetFootprint(Vector2i size, Vector2i anchor, int rotation, List<Vector2i> footprint)
    {
        footprint.Clear();
        for (var x = 0; x < size.X; x++)
        {
            for (var y = 0; y < size.Y; y++)
            {
                footprint.Add(anchor + CEDungeonSystem.RotateTile(new Vector2i(x, y), rotation));
            }
        }
    }
}
