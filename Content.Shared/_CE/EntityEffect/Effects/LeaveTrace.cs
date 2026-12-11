using Content.Shared._CE.Traces;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared._CE.EntityEffect.Effects;

/// <summary>
/// Leaves a trace of the given kind and adds a mark of the author to it. The place comes from
/// <see cref="CEEntityEffect.EffectTarget"/>: the floor under that entity,
/// or the entity itself when <see cref="Attach"/> is set.
/// </summary>
public sealed partial class CELeaveTrace : CEEntityEffectBase<CELeaveTrace>
{
    /// <summary>
    /// The trace kind.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<CETraceKindPrototype> Trace;

    /// <summary>
    /// Hang the trace on the target entity instead of the floor under it.
    /// </summary>
    [DataField]
    public bool Attach;

    /// <summary>
    /// Whose marks the trace takes.
    /// </summary>
    [DataField]
    public CEEffectTarget Author = CEEffectTarget.User;

    /// <summary>
    /// Overrides how long the trace kind lasts.
    /// </summary>
    [DataField]
    public TimeSpan? Lifetime;
}

public sealed partial class CELeaveTraceEffectSystem : CEEntityEffectSystem<CELeaveTrace>
{
    [Dependency] private CETraceSystem _trace = default!;
    [Dependency] private IGameTiming _timing = default!;

    protected override void Effect(ref CEEntityEffectEvent<CELeaveTrace> args)
    {
        var author = ResolveEffectEntity(args.Args, args.Effect.Author);
        var expires = args.Effect.Lifetime == null ? null : _timing.CurTime + args.Effect.Lifetime;

        if (args.Effect.Attach)
        {
            if (ResolveEffectEntity(args.Args, args.Effect.EffectTarget) is { } parent)
                _trace.LeaveTraceOn(args.Effect.Trace, parent, author, expires);

            return;
        }

        if (TryResolveEffectCoordinates(args.Args, args.Effect.EffectTarget, out var coords))
            _trace.LeaveTraceAt(args.Effect.Trace, coords, author, expires);
    }
}
