using System.Numerics;
using Content.Shared._CE.Water;

namespace Content.Client._CE.Water;

/// <summary>
/// Predicts the local mob being carried by currents, from the rounded currents the server sends.
/// </summary>
public sealed partial class CEWaterCurrentController : CESharedWaterCurrentController
{
    [Dependency] private CEClientWaterSystem _water = default!;

    protected override bool HasCurrents(EntityUid grid)
    {
        return _water.HasCurrents(grid);
    }

    protected override bool TryGetCurrent(EntityUid grid, Vector2i tile, out Vector2 current, out float mass)
    {
        return _water.TryGetCurrent(grid, tile, out current, out mass);
    }
}
