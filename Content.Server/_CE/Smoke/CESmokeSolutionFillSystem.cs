using Content.Server._CE.Weather.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.FixedPoint;
using Content.Shared.Nutrition.Components;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;

namespace Content.Server._CE.Smoke;

/// <summary>
/// Reagent clouds fill everything the rain fills (<see cref="CEWeatherRefillableComponent"/>): plants, open cups,
/// barrels. A receiver on the tile gets the same dose per second as someone breathing the cloud.
/// </summary>
public sealed partial class CESmokeSolutionFillSystem : EntitySystem
{
    private static readonly TimeSpan Frequency = TimeSpan.FromSeconds(1);

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;

    [Dependency] private EntityQuery<MapGridComponent> _gridQuery = default!;
    [Dependency] private EntityQuery<OpenableComponent> _openableQuery = default!;

    private readonly HashSet<Entity<CEWeatherRefillableComponent>> _receivers = new();

    /// <summary>
    /// Receivers already served this tick: overlapping clouds do not stack, same as for people.
    /// </summary>
    private readonly HashSet<EntityUid> _filled = new();

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _filled.Clear();

        var query = EntityQueryEnumerator<SmokeComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var smoke, out var xform))
        {
            if (!TryComp<CESmokeSolutionFillComponent>(uid, out var fill))
            {
                AddComp<CESmokeSolutionFillComponent>(uid).NextFillTime = _timing.CurTime + Frequency;
                continue;
            }

            if (_timing.CurTime < fill.NextFillTime)
                continue;

            fill.NextFillTime += Frequency;
            Fill((uid, smoke), xform);
        }
    }

    private void Fill(Entity<SmokeComponent> cloud, TransformComponent xform)
    {
        if (xform.GridUid is not { } gridUid || !_gridQuery.TryGetComponent(gridUid, out var grid))
            return;

        if (!_solutionContainer.ResolveSolution(cloud.Owner, SmokeComponent.SolutionName, ref cloud.Comp.Solution, out var solution) ||
            solution.Volume <= 0)
            return;

        var tile = _map.TileIndicesFor(gridUid, grid, xform.Coordinates);

        _receivers.Clear();
        _lookup.GetLocalEntitiesIntersecting(gridUid, tile, _receivers, flags: LookupFlags.Uncontained, gridComp: grid);

        foreach (var receiver in _receivers)
        {
            var receiverXform = Transform(receiver);

            // Held and stored things are out of reach, and a neighbour sticking into the tile belongs to its own
            if (receiverXform.ParentUid != gridUid || _map.TileIndicesFor(gridUid, grid, receiverXform.Coordinates) != tile)
                continue;

            if (_openableQuery.TryGetComponent(receiver, out var openable) && !openable.Opened)
                continue;

            if (!_solutionContainer.ResolveSolution(receiver.Owner, receiver.Comp.Solution, ref receiver.Comp.SolutionEntity, out var target) ||
                !_filled.Add(receiver))
                continue;

            var amount = FixedPoint2.Min(cloud.Comp.TransferRate, target.AvailableVolume);
            if (amount <= 0)
                continue;

            var portion = solution.Clone().SplitSolution(amount);
            _solutionContainer.TryAddSolution(receiver.Comp.SolutionEntity.Value, portion);
        }
    }
}
