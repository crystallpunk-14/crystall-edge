using Content.Server._CE.Procedural.Environs.Buffer;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Procedural.Environs.Masks;

/// <summary>
/// Matches cells holding an entity of <see cref="Entities"/> or one whose prototype has any of <see cref="Components"/>,
/// natural or drawn by the city alike.
/// </summary>
public sealed partial class EntityMask : CEEnvironsMask
{
    [DataField]
    public List<EntProtoId> Entities = new();

    /// <summary>
    /// Registered component names, e.g. <c>CERockReplacementMarker</c>.
    /// </summary>
    [DataField]
    public List<string> Components = new();

    public override bool Matches(CEEnvironsContext context, CEEnvironsLevel level, int i)
    {
        if (level.Entities[i] is { } ent && Fits(context.Buffer, ent))
            return true;

        if (!level.Extras.TryGetValue(i, out var extras))
            return false;

        foreach (var extra in extras)
        {
            if (Fits(context.Buffer, extra.Proto))
                return true;
        }

        return false;
    }

    public bool Fits(CEEnvironsBuffer buffer, string proto)
    {
        foreach (var id in Entities)
        {
            if (id.Id == proto)
                return true;
        }

        foreach (var component in Components)
        {
            if (buffer.HasComponent(proto, component))
                return true;
        }

        return false;
    }
}
