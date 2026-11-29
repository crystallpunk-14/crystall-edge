using System.Numerics;
using Content.Shared._CE.Water;

namespace Content.Server._CE.Water;

public sealed partial class CEWaterCurrentController : CESharedWaterCurrentController
{
    [Dependency] private CEWaterSystem _water = default!;

    protected override bool HasCurrents(EntityUid grid)
    {
        return _water.HasCurrents(grid);
    }

    protected override bool TryGetCurrent(EntityUid grid, Vector2i tile, out Vector2 current, out float mass)
    {
        mass = 0f;
        if (!_water.TryGetCurrent(grid, tile, out current))
            return false;

        mass = _water.GetMass(grid, tile);
        return true;
    }
}
