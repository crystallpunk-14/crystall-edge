using System.Numerics;
using Content.Server._CE.ZLevels.Core;
using Content.Server.Airtight;
using Content.Shared._CE.Water;
using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared.CCVar;
using JetBrains.Annotations;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Random;

namespace Content.Server._CE.Water;

/// <summary>
/// Simulated water: every tile holds a water mass, 1 being a tile filled up to the full height of its z-level.
/// Water falls through holes to the z-level below, levels out with its neighbours and flows around walls, and under
/// pressure rises through holes into the level above, so connected shafts and flooded stairwells fill like real ones.
/// Walls and closed doors (<see cref="AirtightComponent"/>) hold it back.
/// </summary>
public sealed partial class CEWaterSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private CEZLevelsSystem _zLevels = default!;
    [Dependency] private SharedMapSystem _map = default!;

    [Dependency] private EntityQuery<AirtightComponent> _airtightQuery = default!;
    [Dependency] private EntityQuery<CEWaterGridComponent> _waterQuery = default!;
    [Dependency] private EntityQuery<CEZMapComponent> _zMapQuery = default!;
    [Dependency] private EntityQuery<MapGridComponent> _gridQuery = default!;

    private static readonly Vector2i[] Sides =
    [
        new(1, 0), new(-1, 0), new(0, 1), new(0, -1),
    ];

    public override void Initialize()
    {
        base.Initialize();

        _config.OnValueChanged(CCVars.CEWaterEnabled, v => _enabled = v, true);
        _config.OnValueChanged(CCVars.CEWaterStepInterval, v => _stepInterval = v, true);
        _config.OnValueChanged(CCVars.CEWaterMaxProcessTime, v => _maxProcessTime = v, true);
        _config.OnValueChanged(CCVars.CEWaterNetworkInterval, v => _networkInterval = v, true);

        _player.PlayerStatusChanged += OnPlayerStatusChanged;
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _player.PlayerStatusChanged -= OnPlayerStatusChanged;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        UpdateSimulation(frameTime);
        UpdateNetwork(frameTime);
    }

    #region API

    /// <summary>
    /// Water mass of a tile: 1 fills it up to the full height of its z-level.
    /// </summary>
    [PublicAPI]
    public float GetMass(EntityUid grid, Vector2i tile)
    {
        return _waterQuery.TryComp(grid, out var water) ? GetMass(water, tile) : 0f;
    }

    /// <summary>
    /// Water mass of the tile under the entity.
    /// </summary>
    [PublicAPI]
    public float GetMass(EntityUid uid, TransformComponent? xform = null)
    {
        return TryGetTile(uid, out var grid, out var tile, xform) ? GetMass(grid, tile) : 0f;
    }

    /// <summary>
    /// Visible water depth (0..7) of a tile.
    /// </summary>
    [PublicAPI]
    public byte GetDepth(EntityUid grid, Vector2i tile)
    {
        return CEWaterChunk.DepthFromMass(GetMass(grid, tile));
    }

    /// <summary>
    /// Visible water depth (0..7) of the tile under the entity.
    /// </summary>
    [PublicAPI]
    public byte GetDepth(EntityUid uid, TransformComponent? xform = null)
    {
        return CEWaterChunk.DepthFromMass(GetMass(uid, xform));
    }

    /// <summary>
    /// Grid and tile under the entity.
    /// </summary>
    [PublicAPI]
    public bool TryGetTile(
        EntityUid uid,
        out Entity<MapGridComponent> grid,
        out Vector2i tile,
        TransformComponent? xform = null)
    {
        grid = default;
        tile = default;

        if (!Resolve(uid, ref xform, false)
            || xform.GridUid is not { } gridUid
            || !_gridQuery.TryComp(gridUid, out var gridComp))
            return false;

        grid = (gridUid, gridComp);
        tile = _map.TileIndicesFor(gridUid, gridComp, xform.Coordinates);
        return true;
    }

    /// <summary>
    /// Sets the water of a tile to the given visible depth (0..7) and wakes the water around it.
    /// Walls and closed doors don't take water.
    /// </summary>
    [PublicAPI]
    public void SetDepth(EntityUid grid, Vector2i tile, byte depth)
    {
        SetMass(grid, tile, Math.Min(depth, CEWaterChunk.MaxDepth) / (float) CEWaterChunk.MaxDepth);
    }

    /// <summary>
    /// Sets the water mass of a tile and wakes the water around it. Walls and closed doors don't take water.
    /// </summary>
    [PublicAPI]
    public void SetMass(EntityUid grid, Vector2i tile, float mass)
    {
        if (!_gridQuery.TryComp(grid, out var gridComp))
            return;

        mass = MathF.Max(mass, 0f);
        if (mass > 0 && IsBlocked((grid, gridComp), tile))
            return;

        if (mass == 0 && !_waterQuery.HasComp(grid))
            return;

        SetMass((grid, EnsureComp<CEWaterGridComponent>(grid)), tile, mass);
    }

    /// <summary>
    /// Pours water into a tile, up to a full tile. Returns how much went in.
    /// </summary>
    [PublicAPI]
    public float AddMass(EntityUid grid, Vector2i tile, float amount)
    {
        if (amount <= 0 || !_gridQuery.TryComp(grid, out var gridComp) || IsBlocked((grid, gridComp), tile))
            return 0f;

        var water = EnsureComp<CEWaterGridComponent>(grid);
        var mass = GetMass(water, tile);
        var added = MathF.Min(amount, MathF.Max(0f, MaxMass - mass));
        SetMass((grid, water), tile, mass + added);
        return added;
    }

    /// <summary>
    /// Makes a tile an endless water source holding the given mass (1 is a full tile), or stops it being one (null)
    /// and leaves whatever water it has. Walls and closed doors can't be sources.
    /// </summary>
    [PublicAPI]
    public void SetSource(EntityUid grid, Vector2i tile, float? mass)
    {
        if (!_gridQuery.TryComp(grid, out var gridComp))
            return;

        if (mass is not { } sourceMass)
        {
            if (_waterQuery.TryComp(grid, out var existing) && RemoveSource((grid, existing), tile))
                WakeAround((grid, existing), tile);

            return;
        }

        if (IsBlocked((grid, gridComp), tile))
            return;

        sourceMass = Math.Clamp(sourceMass, 0f, MaxMass);
        var water = EnsureComp<CEWaterGridComponent>(grid);
        RemoveSource((grid, water), tile);
        water.Sources[tile] = sourceMass;
        SetMass((grid, water), tile, sourceMass);
        WakeAround((grid, water), tile);
    }

    /// <summary>
    /// Makes a tile an endless river: a source holding the given mass whose water always flows with the given
    /// current (tiles per second), carrying along whatever swims or floats in it.
    /// Walls and closed doors can't be rivers.
    /// </summary>
    [PublicAPI]
    public void SetRiver(EntityUid grid, Vector2i tile, float mass, Vector2 current)
    {
        SetSource(grid, tile, mass);

        if (!_waterQuery.TryComp(grid, out var water) || !water.Sources.ContainsKey(tile))
            return;

        if (current.Length() > CESharedWaterCurrentController.MaxCurrent)
            current = Vector2.Normalize(current) * CESharedWaterCurrentController.MaxCurrent;

        water.Rivers[tile] = current;
        water.Currents.Remove(tile);
        water.DirtyChunks.Add(CEWaterChunk.GetChunkIndices(tile));
    }

    /// <summary>
    /// Whether the tile is a river (see <see cref="SetRiver"/>).
    /// </summary>
    [PublicAPI]
    public bool IsRiver(EntityUid grid, Vector2i tile)
    {
        return _waterQuery.TryComp(grid, out var water) && water.Rivers.ContainsKey(tile);
    }

    /// <summary>
    /// Stops the tile being a source or a river, leaving its water. Returns whether it was a source.
    /// </summary>
    private bool RemoveSource(Entity<CEWaterGridComponent> ent, Vector2i tile)
    {
        if (ent.Comp.Rivers.Remove(tile))
            ent.Comp.DirtyChunks.Add(CEWaterChunk.GetChunkIndices(tile));

        return ent.Comp.Sources.Remove(tile);
    }

    /// <summary>
    /// Makes many tiles endless sources holding the given mass at once, e.g. a generated ocean. Only tiles at the edge
    /// of the set are woken: still water in the middle of a sea has nowhere to flow.
    /// Walls and closed doors are skipped.
    /// </summary>
    [PublicAPI]
    public void PlaceSources(EntityUid grid, IReadOnlySet<Vector2i> tiles, float mass)
    {
        if (tiles.Count == 0 || !_gridQuery.TryComp(grid, out var gridComp))
            return;

        mass = Math.Clamp(mass, 0f, MaxMass);
        var water = EnsureComp<CEWaterGridComponent>(grid);

        foreach (var tile in tiles)
        {
            if (IsBlocked((grid, gridComp), tile))
                continue;

            water.Sources[tile] = mass;

            var chunkIndices = CEWaterChunk.GetChunkIndices(tile);
            if (!water.Chunks.TryGetValue(chunkIndices, out var chunk))
            {
                chunk = new CEWaterMassChunk();
                water.Chunks[chunkIndices] = chunk;
            }

            chunk.Mass[CEWaterChunk.GetIndex(tile)] = mass;
            water.DirtyChunks.Add(chunkIndices);
        }

        foreach (var tile in tiles)
        {
            foreach (var offset in Sides)
            {
                if (tiles.Contains(tile + offset))
                    continue;

                WakeAround((grid, water), tile);
                break;
            }
        }
    }

    /// <summary>
    /// Whether the tile is an endless water source.
    /// </summary>
    [PublicAPI]
    public bool IsSource(EntityUid grid, Vector2i tile)
    {
        return _waterQuery.TryComp(grid, out var water) && water.Sources.ContainsKey(tile);
    }

    /// <summary>
    /// Number of endless water source tiles on a grid.
    /// </summary>
    [PublicAPI]
    public int GetSourceCount(EntityUid grid)
    {
        return _waterQuery.TryComp(grid, out var water) ? water.Sources.Count : 0;
    }

    /// <summary>
    /// Total water mass on a grid.
    /// </summary>
    [PublicAPI]
    public float GetTotalMass(EntityUid grid)
    {
        if (!_waterQuery.TryComp(grid, out var water))
            return 0f;

        var total = 0f;
        foreach (var chunk in water.Chunks.Values)
        {
            foreach (var mass in chunk.Mass)
            {
                total += mass;
            }
        }

        return total;
    }

    /// <summary>
    /// The grid of the z-level <paramref name="offset"/> levels above (positive) or below (negative) this grid.
    /// Only CE z-levels, whose map entity is also the grid, have neighbours; tile indices match between them.
    /// </summary>
    [PublicAPI]
    public bool TryGetZGrid(EntityUid grid, int offset, out Entity<MapGridComponent> other)
    {
        other = default;

        if (!_zMapQuery.TryComp(grid, out var zMap)
            || !_zLevels.TryMapOffset((grid, zMap), offset, out var otherMap)
            || !_gridQuery.TryComp(otherMap, out var otherGrid))
            return false;

        other = (otherMap, otherGrid);
        return true;
    }

    /// <summary>
    /// A floor tile holds water on its own z-level; without one, water falls to the level below.
    /// </summary>
    [PublicAPI]
    public bool HasFloor(Entity<MapGridComponent> grid, Vector2i tile)
    {
        return _map.TryGetTileRef(grid, grid.Comp, tile, out var tileRef) && !tileRef.Tile.IsEmpty;
    }

    /// <summary>
    /// Walls and closed doors keep water out of their tile.
    /// </summary>
    [PublicAPI]
    public bool IsBlocked(Entity<MapGridComponent> grid, Vector2i tile)
    {
        if (!_waterQuery.TryComp(grid, out var water))
            return ComputeBlocked(grid, tile);

        if (water.BlockedCache.TryGetValue(tile, out var blocked))
            return blocked;

        blocked = ComputeBlocked(grid, tile);
        water.BlockedCache[tile] = blocked;
        return blocked;
    }

    private bool ComputeBlocked(Entity<MapGridComponent> grid, Vector2i tile)
    {
        var anchored = _map.GetAnchoredEntitiesEnumerator(grid, grid.Comp, tile);
        while (anchored.MoveNext(out var uid))
        {
            if (_airtightQuery.TryComp(uid, out var airtight) && airtight.AirBlocked)
                return true;
        }

        return false;
    }

    #endregion

    #region World changes

    [SubscribeLocalEvent]
    private void OnWaterStartup(Entity<CEWaterGridComponent> ent, ref ComponentStartup args)
    {
        // Water loaded with a map may have been saved mid-flow: let it settle once.
        foreach (var (chunkIndices, chunk) in ent.Comp.Chunks)
        {
            for (var i = 0; i < chunk.Mass.Length; i++)
            {
                if (chunk.Mass[i] > 0)
                    ent.Comp.Active.Add(CEWaterChunk.GetTile(chunkIndices, i));
            }

            ent.Comp.DirtyChunks.Add(chunkIndices);
        }
    }

    [SubscribeLocalEvent]
    private void OnTileChanged(Entity<CEWaterGridComponent> ent, ref TileChangedEvent args)
    {
        foreach (var change in args.Changes)
        {
            ent.Comp.BlockedCache.Remove(change.GridIndices);
            WakeAround(ent, change.GridIndices);
        }
    }

    [SubscribeLocalEvent]
    private void OnAirtightChanged(ref AirtightChanged args)
    {
        var (gridUid, tile) = args.Position;
        if (!gridUid.IsValid())
            return;

        if (_waterQuery.TryComp(gridUid, out var water))
        {
            water.BlockedCache.Remove(tile);
            WakeAround((gridUid, water), tile);
        }

        // Water resting on top of a wall may fall once the wall is gone, and water below may rise into its place.
        if (TryGetZGrid(gridUid, 1, out var above) && _waterQuery.TryComp(above, out var aboveWater))
            Wake(aboveWater, tile);

        if (TryGetZGrid(gridUid, -1, out var below) && _waterQuery.TryComp(below, out var belowWater))
            Wake(belowWater, tile);
    }

    #endregion

    private static float GetMass(CEWaterGridComponent water, Vector2i tile)
    {
        return water.Chunks.TryGetValue(CEWaterChunk.GetChunkIndices(tile), out var chunk)
            ? chunk.Mass[CEWaterChunk.GetIndex(tile)]
            : 0f;
    }

    private void SetMass(Entity<CEWaterGridComponent> ent, Vector2i tile, float mass)
    {
        if (mass < MinMass)
            mass = 0f;

        var chunkIndices = CEWaterChunk.GetChunkIndices(tile);
        if (!ent.Comp.Chunks.TryGetValue(chunkIndices, out var chunk))
        {
            if (mass == 0)
                return;

            chunk = new CEWaterMassChunk();
            ent.Comp.Chunks[chunkIndices] = chunk;
        }

        var index = CEWaterChunk.GetIndex(tile);
        var old = chunk.Mass[index];
        if (old == mass)
            return;

        chunk.Mass[index] = mass;

        if (mass == 0 && chunk.IsEmpty())
            ent.Comp.Chunks.Remove(chunkIndices);

        if (CEWaterChunk.DepthFromMass(old) != CEWaterChunk.DepthFromMass(mass))
            ent.Comp.DirtyChunks.Add(chunkIndices);

        WakeAround(ent, tile);
    }

    /// <summary>
    /// Wakes a tile, its four sides and the tiles above and below it, which it may now flow into or take water from.
    /// </summary>
    private void WakeAround(Entity<CEWaterGridComponent> ent, Vector2i tile)
    {
        Wake(ent.Comp, tile);
        foreach (var offset in Sides)
        {
            Wake(ent.Comp, tile + offset);
        }

        if (TryGetZGrid(ent, 1, out var above) && _waterQuery.TryComp(above, out var aboveWater))
            Wake(aboveWater, tile);

        if (TryGetZGrid(ent, -1, out var below) && _waterQuery.TryComp(below, out var belowWater))
            Wake(belowWater, tile);
    }

    private static void Wake(CEWaterGridComponent water, Vector2i tile)
    {
        water.Active.Add(tile);
        water.IdleSteps.Remove(tile);
    }

    private static void Sleep(CEWaterGridComponent water, Vector2i tile)
    {
        water.Active.Remove(tile);
        water.IdleSteps.Remove(tile);
    }
}
