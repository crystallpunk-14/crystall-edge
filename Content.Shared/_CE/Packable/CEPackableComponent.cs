using Content.Shared.Tools;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Packable;

/// <summary>
/// Structure that a tool turns back into an item.
/// </summary>
[RegisterComponent, NetworkedComponent, Access(typeof(CEPackableSystem))]
public sealed partial class CEPackableComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Result;

    [DataField]
    public int Count = 1;

    /// <summary>
    /// A tool with any of these qualities packs the structure.
    /// </summary>
    [DataField]
    public List<ProtoId<ToolQualityPrototype>> Qualities = new() { "CEMatterManipulation" };

    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(1);
}
