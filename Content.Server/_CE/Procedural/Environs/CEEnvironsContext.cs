using Content.Server._CE.Procedural.Environs.Buffer;
using Content.Server._CE.Procedural.Environs.Masks;
using Content.Server.Parallax;
using Content.Shared.Maps;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._CE.Procedural.Environs;

/// <summary>
/// Everything a step needs. <see cref="City"/> picks the region: city steps touch only the drawn city, the rest only
/// what lies outside it. <see cref="Points"/> holds the named positions of the map and of the step's modifier.
/// </summary>
public sealed record CEEnvironsContext(
    CEEnvironsBuffer Buffer,
    IEntityManager EntityManager,
    IPrototypeManager Prototype,
    ITileDefinitionManager TileDefs,
    TileSystem TileSystem,
    BiomeSystem Biome,
    CEDungeonSystem Dungeon,
    int Seed,
    Vector2i Center,
    bool City,
    IReadOnlyDictionary<string, List<Vector2i>> Points)
{
    /// <summary>
    /// Levels the running step works on, picked by its level filter.
    /// </summary>
    public IReadOnlyList<CEEnvironsLevel> Levels { get; init; } = Array.Empty<CEEnvironsLevel>();

    public bool InRegion(CEEnvironsLevel level, int i) => level.InCity(i) == City;

    public IRobustRandom CreateRandom(int salt = 0)
    {
        IRobustRandom random = new RobustRandom();
        random.SetSeed(Seed + salt);
        return random;
    }

    /// <summary>
    /// Snapshot of the level's cells in the region that pass every mask.
    /// </summary>
    public List<int> Cells(CEEnvironsLevel level, List<CEEnvironsMask> masks)
    {
        var cells = new List<int>();
        for (var i = 0; i < Buffer.Count; i++)
        {
            if (InRegion(level, i) && CEEnvironsMask.PassesAll(this, level, i, masks))
                cells.Add(i);
        }

        return cells;
    }

    /// <summary>
    /// A random variant of the tile; <c>Space</c> gives the empty tile.
    /// </summary>
    public Tile GetTile(ProtoId<ContentTileDefinition> id, IRobustRandom random)
    {
        var def = (ContentTileDefinition) TileDefs[id];
        return def.TileId == Tile.Empty.TypeId ? Tile.Empty : TileSystem.GetVariantTile(def, random);
    }
}
