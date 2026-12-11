using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._CE.StatusEffect.ViewLayer;

/// <summary>
/// Adds visibility layers to what the affected entity's eyes see.
/// </summary>
[RegisterComponent]
public sealed partial class CEViewLayerStatusEffectComponent : Component
{
    [DataField(customTypeSerializer: typeof(FlagSerializer<VisibilityMaskLayer>))]
    public int Layers;
}
