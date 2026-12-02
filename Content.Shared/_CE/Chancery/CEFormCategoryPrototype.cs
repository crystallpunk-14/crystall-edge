using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._CE.Chancery;

/// <summary>
/// A group of forms in the accounting desk window.
/// </summary>
[Prototype("formCategory")]
public sealed partial class CEFormCategoryPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public SpriteSpecifier Icon = default!;

    /// <summary>
    /// Categories are listed by ascending order.
    /// </summary>
    [DataField]
    public int Order;
}
