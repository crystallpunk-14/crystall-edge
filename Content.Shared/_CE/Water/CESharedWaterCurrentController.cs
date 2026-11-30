using System.Numerics;
using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared._CE.ZLevels.Core.EntitySystems;
using Content.Shared.Friction;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Controllers;

namespace Content.Shared._CE.Water;

/// <summary>
/// Flowing water carries things along. Items are pulled towards the speed of the current, harder the deeper they
/// float. Mobs are pushed too: swimmers almost as hard as items, wading mobs only a little, and both can still move
/// against it. Only the push along the current is added, so paddling across it isn't held back.
/// Swimmers on the surface of full water are on the level above it, and get the current of the water under them.
/// </summary>
public abstract partial class CESharedWaterCurrentController : VirtualController
{
    /// <summary>
    /// Fastest current, in tiles per second.
    /// </summary>
    public const float MaxCurrent = 3f;

    /// <summary>
    /// How fast a body is pulled up to the speed of the current, per second, in water a whole level deep.
    /// </summary>
    private const float ItemPull = 6f;

    private const float SwimmerPull = 3f;

    private const float WaderPull = 1.2f;

    /// <summary>
    /// Water mass from which items float and are carried at full pull, and mobs swim.
    /// </summary>
    private const float FloatMass = 4f / 7f;

    /// <summary>
    /// Water this full has a surface on the level above, and carries swimmers on it.
    /// </summary>
    private const float SurfaceMass = 0.95f;

    [Dependency] private CESharedZLevelsSystem _zLevels = default!;
    [Dependency] private SharedMapSystem _map = default!;

    [Dependency] private EntityQuery<MapGridComponent> _gridQuery = default!;
    [Dependency] private EntityQuery<CEZMapComponent> _zMapQuery = default!;
    [Dependency] private EntityQuery<InputMoverComponent> _moverQuery = default!;

    public override void Initialize()
    {
        UpdatesAfter.Add(typeof(SharedMoverController));
        UpdatesAfter.Add(typeof(TileFrictionController));

        base.Initialize();
    }

    /// <summary>
    /// Whether any water on the grid flows.
    /// </summary>
    protected abstract bool HasCurrents(EntityUid grid);

    /// <summary>
    /// Current of a tile in tiles per second, and its water mass (1 fills the tile up to the next level).
    /// </summary>
    protected abstract bool TryGetCurrent(EntityUid grid, Vector2i tile, out Vector2 current, out float mass);

    public override void UpdateBeforeSolve(bool prediction, float frameTime)
    {
        base.UpdateBeforeSolve(prediction, frameTime);

        var query = EntityQueryEnumerator<CEZPhysicsComponent, PhysicsComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var zPhysics, out var physics, out var xform))
        {
            if (prediction && !physics.Predict)
                continue;

            // Ghosts and other bodies that z-gravity doesn't pull aren't in the water at all.
            if (!zPhysics.VelocityGravity || xform.Anchored)
                continue;

            if (physics.BodyType is not (BodyType.Dynamic or BodyType.KinematicController))
                continue;

            var grid = xform.ParentUid;
            var below = GetLevelBelow(grid);
            if (!HasCurrents(grid) && (below == null || !HasCurrents(below.Value)))
                continue;

            if (!_gridQuery.TryComp(grid, out var gridComp))
                continue;

            var tile = new Vector2i(
                (int) MathF.Floor(xform.LocalPosition.X / gridComp.TileSize),
                (int) MathF.Floor(xform.LocalPosition.Y / gridComp.TileSize));

            if (!TryGetCurrent(grid, tile, out var current, out var mass)
                && !TryGetSurfaceCurrent((grid, gridComp), below, tile, out current, out mass))
                continue;

            var speed = current.Length();
            if (speed <= 0f)
                continue;

            var floating = MathF.Min(1f, mass / FloatMass);
            var pull = _moverQuery.HasComp(uid)
                ? mass >= FloatMass ? SwimmerPull : WaderPull * floating
                : ItemPull * floating;

            // Only what the body lacks of the current's speed along it is made up.
            var direction = current / speed;
            var lacking = speed - Vector2.Dot(physics.LinearVelocity, direction);
            if (lacking <= 0f)
                continue;

            var push = MathF.Min(lacking, lacking * pull * frameTime);
            PhysicsSystem.SetLinearVelocity(uid, physics.LinearVelocity + direction * push, body: physics);
        }
    }

    private EntityUid? GetLevelBelow(EntityUid grid)
    {
        if (!_zMapQuery.TryComp(grid, out var zMap) || !_zLevels.TryMapDown((grid, zMap), out var below))
            return null;

        return below.Owner;
    }

    /// <summary>
    /// Current of full water right under an open tile: the surface the tile shows.
    /// </summary>
    private bool TryGetSurfaceCurrent(
        Entity<MapGridComponent> grid,
        EntityUid? below,
        Vector2i tile,
        out Vector2 current,
        out float mass)
    {
        current = Vector2.Zero;
        mass = 0f;

        if (below == null)
            return false;

        if (_map.TryGetTileRef(grid, grid.Comp, tile, out var tileRef) && !tileRef.Tile.IsEmpty)
            return false;

        return TryGetCurrent(below.Value, tile, out current, out mass) && mass >= SurfaceMass;
    }
}
