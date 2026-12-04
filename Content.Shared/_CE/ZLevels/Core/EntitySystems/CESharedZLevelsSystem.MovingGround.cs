using Content.Shared._CE.ZLevels.Core.Components;

namespace Content.Shared._CE.ZLevels.Core.EntitySystems;

/// <summary>
/// Moving ground: unanchored Z-physics bodies with <see cref="CEZLevelHighGroundComponent.Moving"/>, like lift
/// platforms. Whatever is on such a body's tile has it for ground, as it would have a staircase, and as the body rises
/// or sinks, the ground of whatever is on it is computed anew: it is lifted by <see cref="CEZPhysicsComponent.AutoStep"/>
/// and lands on it going down, crossing into the next level's map along with it.
/// </summary>
public abstract partial class CESharedZLevelsSystem
{
    /// <summary>
    /// How far below an entity moving ground still counts as its ground: anything further down passes under it.
    /// </summary>
    private const float MovingGroundStepHeight = 0.3f;

    /// <summary>
    /// Every moving ground body, so the ground of an entity is found without searching its tile on three maps.
    /// </summary>
    private readonly HashSet<EntityUid> _movingGround = new();

    private readonly HashSet<EntityUid> _movingGroundRiders = new();

    [SubscribeLocalEvent]
    private void OnHighGroundStartup(Entity<CEZLevelHighGroundComponent> ent, ref ComponentStartup args)
    {
        if (ent.Comp.Moving)
            _movingGround.Add(ent);
    }

    [SubscribeLocalEvent]
    private void OnHighGroundShutdown(Entity<CEZLevelHighGroundComponent> ent, ref ComponentShutdown args)
    {
        // Whatever stood on it is left standing on air.
        if (_movingGround.Remove(ent))
            RefreshMovingGroundRiders(ent, Transform(ent));
    }

    /// <summary>
    /// The highest moving ground on the target's tile, on its level or the ones next to it, not more than
    /// <see cref="MovingGroundStepHeight"/> above the target: height relative to the target's level.
    /// Moving ground itself stands on no other moving ground: two of them on one tile would lift each other forever.
    /// </summary>
    private bool TryGetMovingGround(Entity<CEZPhysicsComponent> target, out float height, out bool sticky)
    {
        height = float.MinValue;
        sticky = false;

        if (_movingGround.Count == 0 || _movingGround.Contains(target.Owner))
            return false;

        var xform = Transform(target);
        if (xform.MapUid is not { } map)
            return false;

        var worldPos = _transform.GetWorldPosition(xform);
        var found = false;

        foreach (var uid in _movingGround)
        {
            if (uid == target.Owner ||
                !_zHighGroundQuery.TryComp(uid, out var ground) ||
                !ZPhysicsQuery.TryComp(uid, out var groundZ) ||
                !_transformQuery.TryComp(uid, out var groundXform) ||
                groundXform.Anchored ||
                groundXform.MapUid is not { } groundMap ||
                groundXform.GridUid is not { } gridUid ||
                groundXform.ParentUid != gridUid ||
                !_gridQuery.TryComp(gridUid, out var grid))
            {
                continue;
            }

            if (!TryGetZLevelOffset(map, groundMap, out var offset) || Math.Abs(offset) > 1)
                continue;

            if (_map.WorldToTile(gridUid, grid, worldPos) != _map.LocalToTile(gridUid, grid, groundXform.Coordinates) ||
                !TryGetHighGroundHeight((uid, ground), gridUid, grid, worldPos, out var surface))
            {
                continue;
            }

            var groundHeight = offset + groundZ.LocalPosition + surface;
            if (groundHeight > target.Comp.LocalPosition + MovingGroundStepHeight || groundHeight <= height)
                continue;

            height = groundHeight;
            sticky = ground.Stick && target.Comp.Velocity < 0 && target.Comp.Velocity > -2f;
            found = true;
        }

        return found;
    }

    /// <summary>
    /// Computes anew the ground of everything on the moving ground's tile, on its level and the ones next to it, and
    /// wakes it to follow.
    /// </summary>
    private void RefreshMovingGroundRiders(EntityUid ground, TransformComponent xform)
    {
        if (xform.MapUid is not { } map || !_zMapQuery.TryComp(map, out var zMap))
            return;

        var worldPos = _transform.GetWorldPosition(xform);

        _movingGroundRiders.Clear();
        CollectOnTile(map, worldPos);
        if (TryMapUp((map, zMap), out var above))
            CollectOnTile(above, worldPos);
        if (TryMapDown((map, zMap), out var below))
            CollectOnTile(below, worldPos);

        foreach (var uid in _movingGroundRiders)
        {
            if (uid == ground || !ZPhysicsQuery.TryComp(uid, out var z))
                continue;

            RequestCacheMovement((uid, z));
            WakeBody((uid, z));
        }
    }

    private void CollectOnTile(EntityUid map, System.Numerics.Vector2 worldPos)
    {
        if (!_map.TryFindGridAt(map, worldPos, out var gridUid, out var grid))
            return;

        _lookup.GetLocalEntitiesIntersecting(gridUid,
            _map.WorldToTile(gridUid, grid, worldPos),
            _movingGroundRiders,
            flags: LookupFlags.Uncontained,
            gridComp: grid);
    }
}
