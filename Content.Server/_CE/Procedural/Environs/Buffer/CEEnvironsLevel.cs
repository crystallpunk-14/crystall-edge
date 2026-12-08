using System.Numerics;
using Robust.Shared.Map;

namespace Content.Server._CE.Procedural.Environs.Buffer;

/// <summary>
/// One z-level of the <see cref="CEEnvironsBuffer"/>. A cell holds a tile, decals and one natural entity: a later
/// write replaces an earlier one. Only the drawn city and stamped rooms keep several entities in a cell (<see cref="Extras"/>).
/// </summary>
public sealed class CEEnvironsLevel
{
    public readonly CEEnvironsBuffer Buffer;
    public readonly int Z;
    public readonly EntityUid Map;

    public readonly Tile[] Tiles;

    /// <summary>
    /// Tiles as the world had them before generation; only changed cells get written back.
    /// </summary>
    public readonly Tile[] OriginalTiles;

    /// <summary>
    /// The one natural entity of a cell.
    /// </summary>
    public readonly string?[] Entities;

    public readonly CEEnvironsZone[] Zones;

    public readonly Dictionary<int, List<CEEnvironsEntity>> Extras = new();
    public readonly Dictionary<int, List<CEEnvironsDecal>> Decals = new();

    /// <summary>
    /// City entities that already exist in the world and were cleared from the buffer.
    /// </summary>
    public readonly List<EntityUid> Removed = new();

    /// <summary>
    /// The city has a drawn map on this level, so its footprint counts as city here.
    /// </summary>
    public bool Mapped;

    public CEEnvironsLevel(CEEnvironsBuffer buffer, int z, EntityUid map)
    {
        Buffer = buffer;
        Z = z;
        Map = map;
        Tiles = new Tile[buffer.Count];
        OriginalTiles = new Tile[buffer.Count];
        Entities = new string?[buffer.Count];
        Zones = new CEEnvironsZone[buffer.Count];
    }

    public bool InCity(int i) => Mapped && Buffer.City[i];

    public bool Land(int i) => !Tiles[i].IsEmpty;

    public bool Empty(int i) => Tiles[i].IsEmpty && Entities[i] is null && !Extras.ContainsKey(i);

    public bool HasEntities(int i) => Entities[i] is not null || Extras.ContainsKey(i);

    public bool Walkable(int i)
    {
        if (Tiles[i].IsEmpty || Entities[i] is { } ent && Buffer.GetInfo(ent).Solid)
            return false;

        if (!Extras.TryGetValue(i, out var extras))
            return true;

        foreach (var extra in extras)
        {
            if (Buffer.GetInfo(extra.Proto).Solid)
                return false;
        }

        return true;
    }

    public bool Rock(int i)
    {
        if (Entities[i] is { } ent && Buffer.GetInfo(ent).Rock)
            return true;

        if (!Extras.TryGetValue(i, out var extras))
            return false;

        foreach (var extra in extras)
        {
            if (Buffer.GetInfo(extra.Proto).Rock)
                return true;
        }

        return false;
    }

    /// <summary>
    /// An empty tile makes the cell void, so whatever stood there goes with it.
    /// </summary>
    public void SetTile(int i, Tile tile)
    {
        Tiles[i] = tile;
        if (tile.IsEmpty)
            Clear(i);
    }

    public void SetEntity(int i, string? proto)
    {
        Entities[i] = proto;
    }

    /// <summary>
    /// Removes every entity and decal of the cell, the tile stays.
    /// </summary>
    public void Clear(int i)
    {
        Entities[i] = null;
        Decals.Remove(i);

        if (!Extras.Remove(i, out var extras))
            return;

        foreach (var extra in extras)
        {
            if (extra.Existing is { } uid)
                Removed.Add(uid);
        }
    }

    public void AddExtra(int i, CEEnvironsEntity entity)
    {
        if (!Extras.TryGetValue(i, out var list))
        {
            list = new List<CEEnvironsEntity>();
            Extras[i] = list;
        }

        list.Add(entity);
    }

    public void AddDecal(int i, CEEnvironsDecal decal)
    {
        if (!Decals.TryGetValue(i, out var list))
        {
            list = new List<CEEnvironsDecal>();
            Decals[i] = list;
        }

        list.Add(decal);
    }
}

/// <summary>
/// What a cell was made into. Steps read it to keep out of each other's way, e.g. resources never fill a road.
/// </summary>
public enum CEEnvironsZone : byte
{
    Field,
    City,
    Pad,
    Road,
    Room,
    Corridor,
}

/// <summary>
/// An entity that shares its cell with others: drawn in the city (<see cref="Existing"/> set) or stamped with a room.
/// <see cref="Position"/> keeps an exact grid-local spot instead of the tile center.
/// </summary>
public sealed class CEEnvironsEntity(string proto, Angle rotation = default, EntityUid? existing = null)
{
    public string Proto = proto;
    public readonly Angle Rotation = rotation;
    public readonly EntityUid? Existing = existing;

    /// <summary>
    /// Prototype the entity had when it was read from the world; a different <see cref="Proto"/> replaces it.
    /// </summary>
    public readonly string OriginalProto = proto;

    public Vector2? Position;

    /// <summary>
    /// Null keeps whatever anchoring the prototype spawns with.
    /// </summary>
    public bool? Anchored;
}

public readonly record struct CEEnvironsDecal(
    string Id,
    Vector2 Position,
    Color? Color = null,
    Angle Angle = default,
    int ZIndex = 0,
    bool Cleanable = false);
