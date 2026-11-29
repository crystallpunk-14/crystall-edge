using Content.Shared.Placeable;
using Robust.Shared.Analyzers;
using Robust.Shared.Containers;

namespace Content.Server._CE.Workbench;

public sealed partial class CEWorkbenchSystem
{
    private void InitProviders()
    {
    }

    [SubscribeLocalEvent]
    private void OnGetPlaceableResource(Entity<CEWorkbenchPlaceableProviderComponent> ent, ref CEWorkbenchGetResourcesEvent args)
    {
        if (!TryComp<ItemPlacerComponent>(ent, out var placer))
            return;

        args.AddResources(placer.PlacedEntities);
    }

    [SubscribeLocalEvent]
    private void OnItemRemoved(Entity<CEWorkbenchPlaceableProviderComponent> ent, ref ItemRemovedEvent args)
    {
        UpdateUIRecipes(ent.Owner);
    }

    [SubscribeLocalEvent]
    private void OnItemPlaced(Entity<CEWorkbenchPlaceableProviderComponent> ent, ref ItemPlacedEvent args)
    {
        UpdateUIRecipes(ent.Owner);
    }


    [SubscribeLocalEvent]
    private void OnGetUserContainersResource(Entity<CEWorkbenchUserContainersProviderComponent> ent, ref CEWorkbenchGetResourcesEvent args)
    {
        if (args.User is not { } user || TerminatingOrDeleted(user))
            return;

        args.AddResources(_trade.CollectTradeableItems(user));
    }

    [SubscribeLocalEvent]
    private void OnGetContainerResource(Entity<CEWorkbenchContainerProviderComponent> ent, ref CEWorkbenchGetResourcesEvent args)
    {
        if (!_container.TryGetContainer(ent, ent.Comp.ContainerName, out var container))
            return;

        args.AddResources(container.ContainedEntities);
    }

    [SubscribeLocalEvent]
    private void OnInsertedToContainer(Entity<CEWorkbenchContainerProviderComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        UpdateUIRecipes(ent.Owner);
    }

    [SubscribeLocalEvent]
    private void OnRemovedFromContainer(Entity<CEWorkbenchContainerProviderComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        UpdateUIRecipes(ent.Owner);
    }
}

/// <param name="user">The player crafting on the workbench, null for automated crafting.</param>
public sealed class CEWorkbenchGetResourcesEvent(EntityUid? user = null) : EntityEventArgs
{
    public readonly EntityUid? User = user;

    public HashSet<EntityUid> Resources { get; private set; } = new();

    public void AddResource(EntityUid resource)
    {
        Resources.Add(resource);
    }

    public void AddResources(IEnumerable<EntityUid> resources)
    {
        foreach (var resource in resources)
        {
            Resources.Add(resource);
        }
    }
}
