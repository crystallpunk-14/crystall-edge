namespace Content.Shared._CE.Placeable;

/// <summary>
/// Renames a <see cref="CEPlaceableComponent"/> item after the entity it places.
/// </summary>
[RegisterComponent, Access(typeof(CEPlaceableMetadataSystem))]
public sealed partial class CEPlaceableMetadataComponent : Component
{
    /// <summary>
    /// New name of the item, with the placed entity's name passed as the <c>name</c> argument.
    /// </summary>
    [DataField(required: true)]
    public LocId Name;
}
