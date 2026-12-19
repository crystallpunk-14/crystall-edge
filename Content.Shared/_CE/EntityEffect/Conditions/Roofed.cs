using Content.Shared.Light.Components;
using Content.Shared.Light.EntitySystems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Shared._CE.EntityEffect.Conditions;

/// <summary>
/// Passes when the tile of the entity or targeted position is under a roof.
/// </summary>
public sealed partial class Roofed : CEEntityConditionBase<Roofed>
{
    protected override bool SupportsPosition => true;

    protected override bool CheckPosition(EntityCoordinates position, CEEntityEffectArgs args)
    {
        return args.EntityManager.System<CERoofedConditionSystem>().IsRoofed(position);
    }
}

public sealed partial class CERoofedConditionSystem : CEEntityConditionSystem<Roofed>
{
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedRoofSystem _roof = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    protected override void Condition(ref CEEntityConditionEvent<Roofed> args)
    {
        args.Result = IsRoofed(Transform(args.Entity).Coordinates);
    }

    public bool IsRoofed(EntityCoordinates position)
    {
        if (_transform.GetGrid(position) is not { } grid ||
            !TryComp<MapGridComponent>(grid, out var gridComp) ||
            !TryComp<RoofComponent>(grid, out var roof))
            return false;

        return _roof.IsRooved((grid, gridComp, roof), _map.TileIndicesFor(grid, gridComp, position));
    }
}
