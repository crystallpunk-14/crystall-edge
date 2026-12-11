using Content.Shared._CE.Farming;
using Content.Shared._CE.Farming.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Traces;

/// <summary>
/// Traces of farming: the tile remembers which plant was harvested off it.
/// </summary>
public sealed partial class CETraceSystem
{
    private static readonly ProtoId<CETraceKindPrototype> HarvestedKind = "Harvested";

    /// <summary>
    /// A plant harvested whole leaves its name on the tile, with the marks of the harvester.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnPlantHarvested(Entity<CEPlantComponent> ent, ref CEPlantHarvestedEvent args)
    {
        LeaveTraceAt(HarvestedKind, Transform(ent).Coordinates, args.User, subject: Name(ent));
    }
}
