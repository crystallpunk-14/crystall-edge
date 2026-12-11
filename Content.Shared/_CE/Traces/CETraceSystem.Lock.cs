using Content.Shared._CE.LockKey;
using Content.Shared._CE.LockKey.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Traces;

/// <summary>
/// Traces of burglary: scratches of a lockpick that stay on the lock for a while.
/// </summary>
public sealed partial class CETraceSystem
{
    private static readonly ProtoId<CETraceKindPrototype> LockpickedKind = "Lockpicked";

    /// <summary>
    /// A lock opened with a lockpick keeps the marks of the one who picked it.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnLockpicked(Entity<CELockComponent> ent, ref CELockpickedEvent args)
    {
        LeaveTraceOn(LockpickedKind, ent, args.User);
    }
}
