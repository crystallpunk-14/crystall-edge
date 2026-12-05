namespace Content.Server._CE.Workbench;

/// <summary>
/// Provides resources to the workbench from the user crafting on it: held items, pocket items and
/// the contents of any carried storage. Worn equipment itself is never consumed.
/// </summary>
[RegisterComponent]
[Access(typeof(CEWorkbenchSystem))]
public sealed partial class CEWorkbenchUserContainersProviderComponent : Component
{
}
