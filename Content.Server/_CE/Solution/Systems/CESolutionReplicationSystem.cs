using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.FixedPoint;
using Content.Server._CE.Solution.Components;
using Robust.Shared.Timing;

namespace Content.Server._CE.Solution.Systems;

public sealed partial class CESolutionReplicationSystem : EntitySystem
{
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;
    [Dependency] private IGameTiming _timing = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<CESolutionReplicationComponent, SolutionComponent>();
        while (query.MoveNext(out var uid, out var replication, out var soln))
        {
            var solution = soln.Solution;

            // The cycle starts over, so a drop poured into an empty vessel does not double at once
            if (solution.Volume <= FixedPoint2.Zero || solution.AvailableVolume <= FixedPoint2.Zero)
            {
                replication.NextReplication = _timing.CurTime + replication.Interval;
                continue;
            }

            if (_timing.CurTime < replication.NextReplication)
                continue;

            replication.NextReplication = _timing.CurTime + replication.Interval;

            var amount = FixedPoint2.Min(replication.Amount, solution.AvailableVolume);
            var sample = solution.Clone();
            if (sample.Volume > amount)
                sample = sample.SplitSolution(amount);
            else
                sample.ScaleTo(amount);

            _solutionContainer.TryAddSolution((uid, soln), sample);
        }
    }
}
