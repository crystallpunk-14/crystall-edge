using Content.Shared._CE.Procedural;

namespace Content.Server._CE.Procedural.Environs.Dungeons;

/// <summary>
/// A room turned by some quarter turns, with all its tiles measured from the bottom-left corner of the turned box.
/// </summary>
public sealed class CEDungeonRoomVariant
{
    public readonly CEDungeonRoom3DPrototype Room;
    public readonly int Rotation;
    public readonly Vector2i Size;
    public readonly CEDungeonRoomFloor[] Floors;

    /// <summary>
    /// Where the room's origin tile ends up inside the turned box.
    /// </summary>
    public readonly Vector2i Anchor;

    public CEDungeonRoomVariant(CEDungeonRoom3DPrototype room, CEDungeonRoomFloor[] floors, int rotation)
    {
        Room = room;
        Rotation = rotation;

        var corner = CEDungeonSystem.RotateTile(room.Size - Vector2i.One, rotation);
        var min = Vector2i.ComponentMin(Vector2i.Zero, corner);
        Size = Vector2i.ComponentMax(Vector2i.Zero, corner) - min + Vector2i.One;
        Anchor = -min;

        Floors = new CEDungeonRoomFloor[floors.Length];
        for (var f = 0; f < floors.Length; f++)
        {
            var cells = new List<Vector2i>(floors[f].Cells.Count);
            foreach (var cell in floors[f].Cells)
            {
                cells.Add(CEDungeonSystem.RotateTile(cell, rotation) - min);
            }

            var passways = new List<CEDungeonPassway>(floors[f].Passways.Count);
            foreach (var passway in floors[f].Passways)
            {
                passways.Add(new CEDungeonPassway(
                    CEDungeonSystem.RotateTile(passway.Tile, rotation) - min,
                    CEDungeonSystem.RotateTile(passway.Direction, rotation)));
            }

            Floors[f] = new CEDungeonRoomFloor(cells, passways);
        }
    }

    public bool HasPassway(int floor, Vector2i direction)
    {
        if (floor >= Floors.Length)
            return false;

        foreach (var passway in Floors[floor].Passways)
        {
            if (passway.Direction == direction)
                return true;
        }

        return false;
    }
}
