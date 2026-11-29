using System.Numerics;
using Robust.Shared.Analyzers;
using Content.Server.DoAfter;
using Content.Server.Popups;
using Content.Server.Stack;
using Content.Shared._CE.Skill;
using Content.Shared._CE.Trade;
using Content.Shared._CE.Workbench;
using Content.Shared._CE.Workbench.Prototypes;
using Content.Shared.UserInterface;
using Robust.Server.Audio;
using Robust.Server.Containers;
using Robust.Server.GameObjects;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._CE.Workbench;

public sealed partial class CEWorkbenchSystem : EntitySystem
{
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private DoAfterSystem _doAfter = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private UserInterfaceSystem _userInterface = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private StackSystem _stack = default!;
    [Dependency] private ContainerSystem _container = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private PhysicsSystem _physics = default!;
    [Dependency] private CESharedSkillSystem _skill = default!;
    [Dependency] private CESharedTradeSystem _trade = default!;

    private EntityQuery<CEWorkbenchComponent> _workbenchQuery;

    public override void Initialize()
    {
        base.Initialize();
        InitProviders();
        InitAutoCrafter();
        InitUserCrafter();

        _workbenchQuery = GetEntityQuery<CEWorkbenchComponent>();
    }

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<CEWorkbenchComponent> ent, ref MapInitEvent args)
    {
        foreach (var recipe in _proto.EnumeratePrototypes<CEWorkbenchRecipePrototype>())
        {
            if (ent.Comp.Recipes.Contains(recipe))
                continue;

            if (!ent.Comp.RecipeTags.Contains(recipe.Tag))
                continue;

            ent.Comp.Recipes.Add(recipe);
        }
    }

    [SubscribeLocalEvent]
    private void OnBeforeUIOpen(Entity<CEWorkbenchComponent> ent, ref BeforeActivatableUIOpenEvent args)
    {
        ent.Comp.CurrentUser = args.User;
        UpdateUIRecipes((ent, ent.Comp));
    }

    [SubscribeLocalEvent]
    private void OnSetRecipe(Entity<CEWorkbenchComponent> ent, ref CEWorkbenchUiClickRecipeMessage args)
    {
        if (!ent.Comp.Recipes.Contains(args.Recipe))
            return;

        ent.Comp.SelectedRecipe = args.Recipe;
        UpdateUIRecipes((ent, ent.Comp));
    }

    private void UpdateUIRecipes(Entity<CEWorkbenchComponent?> entity)
    {
        if (!Resolve(entity, ref entity.Comp, false))
            return;

        var getResource = new CEWorkbenchGetResourcesEvent(entity.Comp.CurrentUser);
        RaiseLocalEvent(entity, getResource);

        var resources = getResource.Resources;

        var recipes = new List<CEWorkbenchUiRecipesEntry>();
        foreach (var recipeId in entity.Comp.Recipes)
        {
            if (!_proto.Resolve(recipeId, out var indexedRecipe))
                continue;

            // Only show recipes the current user knows, unless the recipe has no skill
            // requirement at all (available to everyone).
            if (entity.Comp.CurrentUser is null)
                continue;

            if (indexedRecipe.RequiredSkill is { } required && !_skill.HaveSkill(entity.Comp.CurrentUser.Value, required))
                continue;

            var canCraft = true;

            foreach (var requirement in indexedRecipe.Requirements)
            {
                if (!requirement.CheckRequirement(EntityManager, _proto, resources))
                {
                    canCraft = false;
                    break;
                }
            }

            var entry = new CEWorkbenchUiRecipesEntry(recipeId, canCraft);

            recipes.Add(entry);
        }

        _userInterface.SetUiState(entity.Owner, CEWorkbenchUiKey.Key, new CEWorkbenchUiRecipesState(recipes, entity.Comp.SelectedRecipe));
    }

    private bool CanCraftRecipe(CEWorkbenchRecipePrototype recipe, HashSet<EntityUid> entities, EntityUid? user = null)
    {
        // Validate the user knows the recipe (server-side), unless it has no skill requirement.
        if (recipe.RequiredSkill is { } required && user is { } u && !_skill.HaveSkill(u, required))
            return false;

        foreach (var req in recipe.Requirements)
        {
            if (!req.CheckRequirement(EntityManager, _proto, entities))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Checks recipe conditions and triggers failure effects.
    /// </summary>
    /// <returns>True if all conditions pass, otherwise false.</returns>
    private bool CheckRecipeConditions(CEWorkbenchRecipePrototype recipe, EntityUid workbench, EntityUid? user)
    {
        var passConditions = true;
        foreach (var condition in recipe.Conditions)
        {
            if (!condition.CheckCondition(EntityManager, _proto, workbench, user))
            {
                condition.FailedEffect(EntityManager, _proto, workbench, user);
                passConditions = false;
            }
            condition.PostCraft(EntityManager, _proto, workbench, user);
        }

        return passConditions;
    }

    /// <summary>
    /// Consumes resources required for crafting.
    /// </summary>
    private void ConsumeRecipeResources(CEWorkbenchRecipePrototype recipe, HashSet<EntityUid> resources)
    {
        foreach (var req in recipe.Requirements)
        {
            req.PostCraft(EntityManager, _proto, resources);
        }
    }

    /// <summary>
    /// Spawns the craft result and places it near the workbench.
    /// </summary>
    private void SpawnRecipeResult(CEWorkbenchRecipePrototype recipe, EntityUid workbench)
    {
        var resultEntities = new HashSet<EntityUid>();
        for (var i = 0; i < recipe.ResultCount; i++)
        {
            var resultEntity = Spawn(recipe.Result);
            resultEntities.Add(resultEntity);
        }

        RaiseLocalEvent(workbench, new CEWorkbenchCraftedEvent(resultEntities));

        // Teleport result to workbench AFTER crafting
        foreach (var resultEntity in resultEntities)
        {
            _transform.SetCoordinates(resultEntity, Transform(workbench).Coordinates.Offset(new Vector2(_random.NextFloat(-0.25f, 0.25f), _random.NextFloat(-0.25f, 0.25f))));

            // Results with a static physics body (e.g. anchorable machines) can end up auto-anchored
            // just from landing on the grid - make sure crafted items are always free to pick up.
            _transform.Unanchor(resultEntity);

            _stack.TryMergeToContacts(resultEntity);
            _physics.WakeBody(resultEntity);
        }
    }
}

/// <summary>
/// Raised on the workbench after the recipe results are spawned, before they are placed in the world.
/// </summary>
public sealed class CEWorkbenchCraftedEvent(HashSet<EntityUid> results) : EntityEventArgs
{
    public readonly HashSet<EntityUid> Results = results;
}
