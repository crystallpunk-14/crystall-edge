using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._CE.Workbench.Prototypes;

[Prototype("workbenchRecipeCategory")]
public sealed partial class CEWorkbenchRecipeCategoryPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = string.Empty;

    [DataField(required: true)]
    public LocId Name;

    /// <summary>
    /// Small icon next to the name in the shop window's side menu.
    /// </summary>
    [DataField(required: true)]
    public SpriteSpecifier Icon = default!;

    [DataField]
    public int Priority = 0; // In descending order. More means it will be first.
}
