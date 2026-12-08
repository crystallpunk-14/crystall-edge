using System.Numerics;
using Content.Server.Procedural;
using Content.Server._CE.Procedural.Environs.Buffer;
using Content.Shared._CE.Procedural;
using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared.Decals;
using Content.Shared.Maps;
using Robust.Shared.EntitySerialization;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._CE.Procedural;

public sealed partial class CEDungeonSystem
{
    private readonly List<CEDungeonRoom3DPrototype> _availableRooms = new();

    /// <summary>
    /// Gets a random dungeon room matching the specified size range.
    /// </summary>
    public CEDungeonRoom3DPrototype? GetRoomPrototype(Random random,
        Vector2i? minSize = null,
        Vector2i? maxSize = null,
        int? minHeight = null,
        int? maxHeight = null)
    {
        _availableRooms.Clear();

        foreach (var proto in _proto.EnumeratePrototypes<CEDungeonRoom3DPrototype>())
        {
            if (minSize is not null && (proto.Size.X < minSize.Value.X || proto.Size.Y < minSize.Value.Y))
                continue;

            if (maxSize is not null && (proto.Size.X > maxSize.Value.X || proto.Size.Y > maxSize.Value.Y))
                continue;

            if (minHeight is not null && proto.Height < minHeight.Value)
                continue;

            if (maxHeight is not null && proto.Height > maxHeight.Value)
                continue;

            _availableRooms.Add(proto);
        }

        if (_availableRooms.Count == 0)
            return null;

        // Weighted random selection.
        var totalWeight = 0f;
        foreach (var r in _availableRooms)
        {
            totalWeight += r.Weight;
        }

        var roll = (float)(random.NextDouble() * totalWeight);
        foreach (var r in _availableRooms)
        {
            roll -= r.Weight;
            if (roll <= 0f)
                return r;
        }

        return _availableRooms[^1];
    }

    /// <summary>
    /// Copies the room's tiles, entities and decals into the buffer with its origin tile on <paramref name="anchor"/>,
    /// turned by <paramref name="rotation"/> quarter turns; floor k of the room lands on level <paramref name="baseZ"/> + k.
    /// Covered cells lose what they held and become <see cref="CEEnvironsZone.Room"/>.
    /// </summary>
    public bool TryStampRoom(CEEnvironsBuffer buffer, CEDungeonRoom3DPrototype room, int baseZ, Vector2i anchor, int rotation)
    {
        if (!_proto.Resolve(room.ZLevelMap, out var indexedZMap))
            return false;

        var angle = new Angle(rotation * Math.PI / 2);
        var bounds = new Box2(room.Offset, room.Offset + room.Size);

        for (var floor = 0; floor < room.Height; floor++)
        {
            if (buffer.GetLevel(baseZ + floor) is not { } level)
            {
                Log.Error($"Room {room.ID} needs level {baseZ + floor}, which the buffer doesn't have.");
                return false;
            }

            var templateMapUid = _maps.GetMapOrInvalid(GetOrCreateTemplate(indexedZMap.Maps[floor]));
            var templateGrid = Comp<MapGridComponent>(templateMapUid);

            for (var x = 0; x < room.Size.X; x++)
            {
                for (var y = 0; y < room.Size.Y; y++)
                {
                    var local = new Vector2i(x, y);
                    var indices = local + room.Offset;
                    if (room.IgnoreTile is { } ignore &&
                        _maps.TryGetTileDef(templateGrid, indices, out var tileDef) &&
                        ignore == tileDef.ID)
                        continue;

                    var i = buffer.Index(anchor + RotateTile(local, rotation));
                    if (i < 0)
                        continue;

                    level.Clear(i);
                    level.Tiles[i] = _maps.GetTileRef(templateMapUid, templateGrid, indices).Tile;
                    level.Zones[i] = CEEnvironsZone.Room;
                }
            }

            foreach (var templateEnt in _lookup.GetEntitiesIntersecting(templateMapUid, bounds, LookupFlags.Uncontained))
            {
                if (_metaQuery.GetComponent(templateEnt).EntityPrototype?.ID is not { } protoId)
                    continue;

                var templateXform = _xformQuery.GetComponent(templateEnt);
                var position = ToBuffer(templateXform.LocalPosition - room.Offset, anchor, angle);
                var i = buffer.Index(position.Floored());
                if (i < 0)
                    continue;

                level.AddExtra(i, new CEEnvironsEntity(protoId, templateXform.LocalRotation + angle)
                {
                    Position = position,
                    Anchored = templateXform.Anchored,
                });
            }

            if (!HasComp<DecalGridComponent>(templateMapUid))
                continue;

            var half = new Vector2(0.5f, 0.5f);
            foreach (var (_, decal) in _decals.GetDecalsIntersecting(templateMapUid, bounds))
            {
                // Decals sit by their bottom-left corner, so the sprite center is what gets turned.
                var position = ToBuffer(decal.Coordinates + half - room.Offset, anchor, angle) - half;
                var decalAngle = (decal.Angle + angle).Reduced();

                if (decalAngle.Equals(Math.PI))
                    position += new Vector2(-1f / 32f, 1f / 32f);
                else if (decalAngle.Equals(-Math.PI / 2f) || decalAngle.Equals(Math.PI * 1.5f))
                    position += new Vector2(-1f / 32f, 0f);
                else if (decalAngle.Equals(Math.PI / 2f))
                    position += new Vector2(0f, 1f / 32f);

                var i = buffer.Index(position.Floored());
                if (i < 0)
                    continue;

                level.AddDecal(i, new CEEnvironsDecal(decal.Id, position, decal.Color, decalAngle, decal.ZIndex, decal.Cleanable));
            }
        }

        return true;
    }

    /// <summary>
    /// Room tile offset turned by <paramref name="rotation"/> quarter turns counter-clockwise.
    /// </summary>
    public static Vector2i RotateTile(Vector2i v, int rotation)
    {
        return ((rotation % 4 + 4) % 4) switch
        {
            1 => new Vector2i(-v.Y, v.X),
            2 => new Vector2i(-v.X, -v.Y),
            3 => new Vector2i(v.Y, -v.X),
            _ => v,
        };
    }

    /// <summary>
    /// Maps a position relative to the room's origin tile corner into the buffer, turning around the origin tile center.
    /// </summary>
    private static Vector2 ToBuffer(Vector2 local, Vector2i anchor, Angle angle)
    {
        var half = new Vector2(0.5f, 0.5f);
        return anchor + half + angle.RotateVec(local - half);
    }

    private MapId GetOrCreateTemplate(ResPath atlasPath)
    {
        var query = AllEntityQuery<DungeonAtlasTemplateComponent>();
        DungeonAtlasTemplateComponent? comp;

        while (query.MoveNext(out var uid, out comp))
        {
            // Exists
            if (comp.Path.Equals(atlasPath))
                return Transform(uid).MapID;
        }

        var opts = new MapLoadOptions
        {
            DeserializationOptions = DeserializationOptions.Default with {PauseMaps = true},
            ExpectedCategory = FileCategory.Map
        };

        if (!_loader.TryLoadGeneric(atlasPath, out var res, opts) || !res.Maps.TryFirstOrNull(out var map))
            throw new Exception("Failed to load dungeon template.");

        comp = AddComp<DungeonAtlasTemplateComponent>(map.Value.Owner);
        comp.Path = atlasPath;
        return map.Value.Comp.MapId;
    }
}
