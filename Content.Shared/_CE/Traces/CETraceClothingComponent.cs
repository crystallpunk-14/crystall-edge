using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Traces;

/// <summary>
/// Clothing that leaves marks on its wearer's traces (fibers, a boot print). Counts in any worn slot except pockets,
/// even under a cloak.
/// </summary>
[RegisterComponent]
public sealed partial class CETraceClothingComponent : Component
{
    [DataField(required: true)]
    public List<ProtoId<CETraceMarkPrototype>> Marks = new();
}
