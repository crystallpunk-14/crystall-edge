using Content.Shared._CE.Traces;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.EntityEffect.Effects;

/// <summary>
/// Leaves a trace of the given kind and adds a mark of the author to it. The place comes from
/// <see cref="CEEntityEffect.EffectTarget"/>: the floor under that entity,
/// or the entity itself when <see cref="Attach"/> is set.
/// </summary>
public sealed partial class CELeaveTrace : CEEntityEffectBase<CELeaveTrace>
{
    /// <summary>
    /// The trace kind: an entity prototype with <see cref="Traces.CETraceComponent"/>.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Trace;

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
    /// Overrides the lifetime of the trace kind, in seconds.
    /// </summary>
    [DataField]
    public float? Lifetime;
}

public sealed partial class CELeaveTraceEffectSystem : CEEntityEffectSystem<CELeaveTrace>
{
    [Dependency] private CETraceSystem _trace = default!;

    protected override void Effect(ref CEEntityEffectEvent<CELeaveTrace> args)
    {
        var author = ResolveEffectEntity(args.Args, args.Effect.Author);

        if (args.Effect.Attach)
        {
            if (ResolveEffectEntity(args.Args, args.Effect.EffectTarget) is { } parent)
                _trace.LeaveTraceOn(args.Effect.Trace, parent, author, args.Effect.Lifetime);

            return;
        }

        if (TryResolveEffectCoordinates(args.Args, args.Effect.EffectTarget, out var coords))
            _trace.LeaveTraceAt(args.Effect.Trace, coords, author, args.Effect.Lifetime);
    }
}
