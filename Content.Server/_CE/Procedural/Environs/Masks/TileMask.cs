using Content.Server._CE.Procedural.Environs.Buffer;
using Content.Shared.Maps;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Procedural.Environs.Masks;

/// <summary>
/// Matches cells whose tile is one of <see cref="Tiles"/>; <c>Space</c> matches void.
/// </summary>
public sealed partial class TileMask : CEEnvironsMask
{
    [DataField(required: true)]
    public List<ProtoId<ContentTileDefinition>> Tiles = new();

    private HashSet<int>? _tileIds;

    public override bool Matches(CEEnvironsContext context, CEEnvironsLevel level, int i)
    {
        if (_tileIds is null)
        {
            _tileIds = new HashSet<int>(Tiles.Count);
            foreach (var tile in Tiles)
            {
                _tileIds.Add(context.TileDefs[tile].TileId);
            }
        }

        return _tileIds.Contains(level.Tiles[i].TypeId);
    }
}

/// <summary>
/// Matches cells with any floor.
/// </summary>
public sealed partial class LandMask : CEEnvironsMask
{
    public override bool Matches(CEEnvironsContext context, CEEnvironsLevel level, int i) => level.Land(i);
}

/// <summary>
/// Matches cells with no entity at all.
/// </summary>
public sealed partial class EmptyMask : CEEnvironsMask
{
    public override bool Matches(CEEnvironsContext context, CEEnvironsLevel level, int i) => !level.HasEntities(i);
}

/// <summary>
/// Matches cells with an entity that blocks walking, e.g. inverted: "no walls or trees here".
/// </summary>
public sealed partial class SolidMask : CEEnvironsMask
{
    public override bool Matches(CEEnvironsContext context, CEEnvironsLevel level, int i) =>
        level.Land(i) && !level.Walkable(i);
}

/// <summary>
/// Matches cells holding rock: walls the landscape keeps.
/// </summary>
public sealed partial class RockMask : CEEnvironsMask
{
    public override bool Matches(CEEnvironsContext context, CEEnvironsLevel level, int i) => level.Rock(i);
}

/// <summary>
/// Matches cells next to rock on the same level.
/// </summary>
public sealed partial class NearRockMask : CEEnvironsMask
{
    private readonly List<int> _neighbours = new();

    public override bool Matches(CEEnvironsContext context, CEEnvironsLevel level, int i)
    {
        context.Buffer.GetNeighbours(i, _neighbours);
        foreach (var n in _neighbours)
        {
            if (level.Rock(n))
                return true;
        }

        return false;
    }
}

/// <summary>
/// Matches cells with a road within <see cref="Distance"/> tiles on the same level.
/// </summary>
public sealed partial class NearRoadMask : CEEnvironsMask
{
    [DataField]
    public int Distance = 1;

    public override bool Matches(CEEnvironsContext context, CEEnvironsLevel level, int i)
    {
        var tile = context.Buffer.Position(i);
        for (var x = -Distance; x <= Distance; x++)
        {
            for (var y = -Distance; y <= Distance; y++)
            {
                var n = context.Buffer.Index(tile + new Vector2i(x, y));
                if (n >= 0 && level.Zones[n] == CEEnvironsZone.Road)
                    return true;
            }
        }

        return false;
    }
}

/// <summary>
/// Matches cells of the listed zones, e.g. roads and corridors.
/// </summary>
public sealed partial class ZoneMask : CEEnvironsMask
{
    [DataField(required: true)]
    public List<CEEnvironsZone> Zones = new();

    public override bool Matches(CEEnvironsContext context, CEEnvironsLevel level, int i) => Zones.Contains(level.Zones[i]);
}

/// <summary>
/// Matches cells with something solid on any level above: the caves and everything under the hills.
/// </summary>
public sealed partial class RoofedMask : CEEnvironsMask
{
    public override bool Matches(CEEnvironsContext context, CEEnvironsLevel level, int i)
    {
        foreach (var (z, other) in context.Buffer.Levels)
        {
            if (z > level.Z && !other.Empty(i))
                return true;
        }

        return false;
    }
}
