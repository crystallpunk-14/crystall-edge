using Content.Shared._CE.DarkVessel;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Traces;

/// <summary>
/// Traces of dark magic that no ability effect in YAML can leave: the vessel swap. Abilities leave their own
/// with the <c>CELeaveTrace</c> effect.
/// </summary>
public sealed partial class CETraceSystem
{
    private static readonly ProtoId<CETraceKindPrototype> DarkMagicKind = "DarkMagic";
    private static readonly ProtoId<CETraceKindPrototype> BlackCracksKind = "BlackCracks";

    private static readonly TimeSpan VesselSwapLifetime = TimeSpan.FromMinutes(20);

    /// <summary>
    /// The abandoned body gets black cracks around the eyes, and the tile remembers the dark magic. The marks are read
    /// now, while the body is still dressed.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnDarkVesselLeftBody(Entity<CETraceAuthorComponent> ent, ref CEDarkVesselLeftBodyEvent args)
    {
        LeaveTraceAt(DarkMagicKind, Transform(ent).Coordinates, ent, _timing.CurTime + VesselSwapLifetime);
        LeaveTraceOn(BlackCracksKind, ent, null);
    }
}
