using Content.Shared._CE.Examine;
using Content.Shared._CE.Traces;
using Content.Shared.Examine;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._CE.Traces;

public sealed partial class CETraceExamineSystem : EntitySystem
{
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    [Dependency] private EntityQuery<CETraceComponent> _traceQuery = default!;

    private static readonly TimeSpan FreshAge = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan RecentAge = TimeSpan.FromMinutes(10);

    private readonly List<string> _texts = new();
    private readonly List<string> _blocks = new();

    /// <summary>
    /// The color of the sense overlay marks.
    /// </summary>
    private const string SenseColor = "#99D4FF";

    [SubscribeLocalEvent]
    private void OnExamineAugment(CEExamineAugmentEvent args)
    {
        if (!_statusEffects.HasEffectComp<CETraceSenseStatusEffectComponent>(args.Examiner))
            return;

        if (!_traceQuery.TryComp(args.Examined, out var trace) || !_examine.IsInDetailsRange(args.Examiner, args.Examined))
            return;

        var now = _timing.CurTime;
        _blocks.Clear();
        foreach (var record in trace.Records)
        {
            // The cleanup may not have come yet.
            if (record.Expires is { } expires && expires <= now)
                continue;

            if (_proto.TryIndex(record.Kind, out var kind))
                _blocks.Add(Describe(kind, record, now));
        }

        if (_blocks.Count == 0)
            return;

        var header = Loc.GetString("ce-trace-examine-header");
        args.AddMarkup($"[italic][color={SenseColor}]{header}\n{string.Join("\n\n", _blocks)}[/color][/italic]");
    }

    private string Describe(CETraceKindPrototype kind, CETraceRecord record, TimeSpan now)
    {
        _texts.Clear();
        foreach (var mark in record.Marks)
        {
            if (_proto.TryIndex(mark, out var proto))
                _texts.Add(Loc.GetString(proto.Text));
        }

        var age = Loc.GetString(GetAgeKey(now - record.Updated));
        var what = Loc.GetString(kind.What, ("subject", record.Subject ?? string.Empty));

        var text = _texts.Count == 0
            ? Loc.GetString("ce-trace-examine-no-marks", ("what", what))
            : Loc.GetString("ce-trace-examine", ("what", what), ("marks", string.Join(" ", _texts)));

        return text + "\n\n" + age;
    }

    private static string GetAgeKey(TimeSpan age)
    {
        if (age <= FreshAge)
            return "ce-trace-age-fresh";

        return age <= RecentAge ? "ce-trace-age-recent" : "ce-trace-age-old";
    }
}
