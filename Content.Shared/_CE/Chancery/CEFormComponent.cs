using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Chancery;

/// <summary>
/// Marks a paper as a composed form. The text of the paper is rendered from these values, so the form is never edited by hand.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CEFormComponent : Component
{
    [DataField(required: true), AutoNetworkedField]
    public ProtoId<CEFormPrototype> Form;

    /// <summary>
    /// Field key to value. Empty means not chosen yet.
    /// </summary>
    [DataField, AutoNetworkedField]
    public Dictionary<string, string> Values = new();
}
