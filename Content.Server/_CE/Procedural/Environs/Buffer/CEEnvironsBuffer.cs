using Content.Shared.Physics;
using Content.Shared.Wall;
using Robust.Shared.Physics;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Procedural.Environs.Buffer;

/// <summary>
/// The whole environs of one station while it is generated: a stack of levels over one rectangle of tiles.
/// Steps only write here; <see cref="CEEnvironsSystem"/> puts the result into the world once at the end.
/// </summary>
public sealed class CEEnvironsBuffer
{
    private readonly IPrototypeManager _proto;
    private readonly IComponentFactory _compFactory;
    private readonly Dictionary<string, CEEnvironsEntityInfo> _info = new();

    /// <summary>
    /// Bottom-left tile of the rectangle.
    /// </summary>
    public readonly Vector2i Origin;

    public readonly int Width;
    public readonly int Height;

    /// <summary>
    /// Levels keyed by z-network depth (main map = 0).
    /// </summary>
    public readonly SortedDictionary<int, CEEnvironsLevel> Levels = new();

    /// <summary>
    /// Footprint of the drawn city, shared by all levels: union of every level's tiles plus the pockets they enclose.
    /// </summary>
    public readonly bool[] City;

    /// <summary>
    /// Island field written by the Island step and read by Mountains: positive on land, rising toward the center.
    /// </summary>
    public float[]? Shore;

    /// <summary>
    /// Spots in front of the ways into the dungeons, for paths to lead to.
    /// </summary>
    public readonly List<(int Z, Vector2i Tile)> Entrances = new();

    /// <summary>
    /// Named places picked so far.
    /// </summary>
    public readonly List<CEEnvironsSite> Sites = new();

    public CEEnvironsBuffer(Box2i bounds, IPrototypeManager proto, IComponentFactory compFactory)
    {
        _proto = proto;
        _compFactory = compFactory;
        Origin = bounds.BottomLeft;
        Width = bounds.Width;
        Height = bounds.Height;
        City = new bool[Width * Height];
    }

    public int Count => Width * Height;

    public CEEnvironsLevel AddLevel(int z, EntityUid map)
    {
        var level = new CEEnvironsLevel(this, z, map);
        Levels[z] = level;
        return level;
    }

    public CEEnvironsLevel? GetLevel(int z)
    {
        return Levels.GetValueOrDefault(z);
    }

    /// <summary>
    /// Cell index of a tile, or -1 outside the rectangle.
    /// </summary>
    public int Index(Vector2i tile)
    {
        var x = tile.X - Origin.X;
        var y = tile.Y - Origin.Y;
        if (x < 0 || y < 0 || x >= Width || y >= Height)
            return -1;

        return y * Width + x;
    }

    public Vector2i Position(int i)
    {
        return new Vector2i(Origin.X + i % Width, Origin.Y + i / Width);
    }

    /// <summary>
    /// The four side neighbours that lie inside the rectangle.
    /// </summary>
    public void GetNeighbours(int i, List<int> result)
    {
        result.Clear();
        var x = i % Width;
        var y = i / Width;
        if (x > 0)
            result.Add(i - 1);
        if (x < Width - 1)
            result.Add(i + 1);
        if (y > 0)
            result.Add(i - Width);
        if (y < Height - 1)
            result.Add(i + Width);
    }

    public CEEnvironsEntityInfo GetInfo(string proto)
    {
        if (_info.TryGetValue(proto, out var info))
            return info;

        info = new CEEnvironsEntityInfo(false, false);
        if (_proto.TryIndex<EntityPrototype>(proto, out var entity))
        {
            var solid = false;
            if (entity.TryGetComponent<FixturesComponent>(out var fixtures, _compFactory))
            {
                foreach (var fixture in fixtures.Fixtures.Values)
                {
                    if (fixture.Hard && (fixture.CollisionLayer & (int) CollisionGroup.Impassable) != 0)
                        solid = true;
                }
            }

            var rock = entity.TryGetComponent<WallComponent>(out _, _compFactory);
            info = new CEEnvironsEntityInfo(solid, rock);
        }

        _info[proto] = info;
        return info;
    }

    /// <summary>
    /// Whether the entity prototype has a component with this registered name, e.g. <c>CERockReplacementMarker</c>.
    /// </summary>
    public bool HasComponent(string proto, string component)
    {
        return _proto.TryIndex<EntityPrototype>(proto, out var entity) && entity.Components.ContainsKey(component);
    }
}

/// <summary>
/// What generation needs to know about an entity prototype. Solid blocks walking; rock is any wall, which the landscape keeps.
/// </summary>
public readonly record struct CEEnvironsEntityInfo(bool Solid, bool Rock);

/// <summary>
/// A named place; <see cref="Path"/> asks for a road to it.
/// </summary>
public readonly record struct CEEnvironsSite(string Id, int Z, Vector2i Tile, int Radius, bool Path);
