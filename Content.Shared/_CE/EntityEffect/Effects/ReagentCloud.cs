using Content.Shared.Chemistry.Reagent;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.EntityEffect.Effects;

/// <summary>
/// Releases a fixed set of reagents as a spreading smoke cloud at the position of the resolved entity.
/// Unlike <see cref="SmokeCloud"/>, nothing has to be stored on the entity itself.
/// Server-side logic is handled by <c>CEReagentCloudEffectSystem</c>.
/// </summary>
public sealed partial class ReagentCloud : CEEntityEffectBase<ReagentCloud>
{
    /// <summary>
    /// What fills the cloud. The total volume also defines how far it spreads.
    /// </summary>
    [DataField(required: true)]
    public List<ReagentQuantity> Reagents = new();

    [DataField]
    public EntProtoId SmokeProto = "CEAlchemyMist";

    /// <summary>
    /// How long the cloud lingers, in seconds.
    /// </summary>
    [DataField]
    public float Duration = 10f;

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/Effects/smoke.ogg");
}
