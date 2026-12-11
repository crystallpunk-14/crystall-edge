using Content.Shared._CE.Examine;
using Content.Shared._CE.Traces;
using Content.Shared.Examine;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._CE.Traces;

public sealed partial class CETraceExamineSystem : EntitySystem
{
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedMapSystem _map = default!;

    [Dependency] private EntityQuery<CETraceComponent> _traceQuery = default!;

    private static readonly TimeSpan FreshAge = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan RecentAge = TimeSpan.FromMinutes(10);

    private readonly List<Entity<CETraceComponent>> _found = new();
    private readonly List<string> _texts = new();

    [SubscribeLocalEvent]
    private void OnExamineAugment(CEExamineAugmentEvent args)
    {
        if (!_statusEffects.HasEffectComp<CETraceSenseStatusEffectComponent>(args.Examiner))
            return;

        _found.Clear();
        var examined = args.Examined;

        if (_traceQuery.HasComp(examined))
            CollectOnTile(examined);
        else
            CollectChildren(examined);

        if (_found.Count == 0 || !_examine.IsInDetailsRange(args.Examiner, examined))
            return;

        foreach (var trace in _found)
        {
            args.AddMarkup(Describe(trace));
        }
    }

    private void CollectOnTile(EntityUid trace)
    {
        var xform = Transform(trace);
        if (!xform.Anchored || !TryComp<MapGridComponent>(xform.GridUid, out var grid))
            return;

        var tile = _map.TileIndicesFor(xform.GridUid.Value, grid, xform.Coordinates);
        var anchored = _map.GetAnchoredEntitiesEnumerator(xform.GridUid.Value, grid, tile);
        while (anchored.MoveNext(out var uid))
        {
            if (_traceQuery.TryComp(uid, out var comp))
                _found.Add((uid.Value, comp));
        }
    }

    private void CollectChildren(EntityUid parent)
    {
        var children = Transform(parent).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (_traceQuery.TryComp(child, out var comp))
                _found.Add((child, comp));
        }
    }

    private string Describe(Entity<CETraceComponent> trace)
    {
        _texts.Clear();
        foreach (var mark in trace.Comp.Marks)
        {
            if (_proto.TryIndex(mark, out var proto))
                _texts.Add(Loc.GetString(proto.Text));
        }

        var age = Loc.GetString(GetAgeKey(_timing.CurTime - trace.Comp.Updated));
        var what = Loc.GetString(trace.Comp.What);

        if (_texts.Count == 0)
            return Loc.GetString("ce-trace-examine-no-marks", ("what", what), ("age", age));

        return Loc.GetString("ce-trace-examine", ("what", what), ("marks", string.Join(" ", _texts)), ("age", age));
    }

    private static string GetAgeKey(TimeSpan age)
    {
        if (age <= FreshAge)
            return "ce-trace-age-fresh";

        return age <= RecentAge ? "ce-trace-age-recent" : "ce-trace-age-old";
    }
}
