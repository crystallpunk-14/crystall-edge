using Content.Server._CE.Procedural.Environs.Buffer;

namespace Content.Server._CE.Procedural.Environs.Masks;

/// <summary>
/// One condition tested against a buffer cell, selected in YAML via <c>!type:</c>. A step combines its masks with
/// AND, each contributing <see cref="Matches"/> XOR <see cref="Inverted"/>.
/// </summary>
[ImplicitDataDefinitionForInheritors]
public abstract partial class CEEnvironsMask
{
    [DataField]
    public bool Inverted { get; set; }

    public abstract bool Matches(CEEnvironsContext context, CEEnvironsLevel level, int i);

    public static bool PassesAll(CEEnvironsContext context, CEEnvironsLevel level, int i, List<CEEnvironsMask> masks)
    {
        foreach (var mask in masks)
        {
            if (mask.Matches(context, level, i) == mask.Inverted)
                return false;
        }

        return true;
    }
}
