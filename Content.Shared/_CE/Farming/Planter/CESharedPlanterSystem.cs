using System.Diagnostics.CodeAnalysis;
using Content.Shared._CE.Farming.Components;
using Content.Shared._CE.Placeable;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Content.Shared.Tag;
using Content.Shared.Verbs;
using Content.Shared.Whitelist;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Farming.Planter;

/// <summary>
/// Planting seeds into <see cref="CEPlanterComponent"/> entities and interacting with the plant inside.
/// </summary>
public sealed partial class CESharedPlanterSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IComponentFactory _compFactory = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private CESharedFarmingSystem _farming = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStackSystem _stack = default!;

    [Dependency] private EntityQuery<CEPlantPottedComponent> _pottedQuery = default!;

    /// <summary>
    /// The plant currently growing in the planter.
    /// </summary>
    public bool TryGetPlant(Entity<CEPlanterComponent?> ent, [NotNullWhen(true)] out EntityUid? plant)
    {
        plant = null;

        if (!Resolve(ent, ref ent.Comp, false)
            || !_container.TryGetContainer(ent, ent.Comp.Slot, out var container))
            return false;

        foreach (var contained in container.ContainedEntities)
        {
            if (!_pottedQuery.HasComp(contained))
                continue;

            plant = contained;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Creates the plant straight inside the planter, as potted instead of rooted. Server only.
    /// </summary>
    public bool TryPlant(Entity<CEPlanterComponent> ent, EntProtoId plantProto, [NotNullWhen(true)] out EntityUid? plant)
    {
        plant = null;

        var container = _container.EnsureContainer<ContainerSlot>(ent, ent.Comp.Slot);
        if (container.ContainedEntity != null)
            return false;

        // The plant must keep receiving the light around the planter
        container.OccludesLight = false;

        var spawned = EntityManager.CreateEntityUninitialized(plantProto, MapCoordinates.Nullspace);

        // Swapped before initialization, so the plant never behaves as one growing from a tile
        RemComp<CEPlantRootedComponent>(spawned);
        EnsureComp<CEPlantPottedComponent>(spawned).Planter = ent;
        EntityManager.AddComponents(spawned, ent.Comp.PlantComponents);
        EntityManager.InitializeAndStartEntity(spawned, doMapInit: true);

        if (!_container.Insert(spawned, container))
        {
            Del(spawned);
            return false;
        }

        plant = spawned;
        return true;
    }

    public bool CanPlant(Entity<CEPlanterComponent> ent, EntityUid user, EntityPrototype plantProto, out LocId reason)
    {
        reason = "ce-planter-unsuitable";

        if (TryGetPlant((ent, ent.Comp), out _))
        {
            reason = "ce-planter-occupied";
            return false;
        }

        if (ent.Comp.Whitelist is { } whitelist && !MatchesPrototype(whitelist, plantProto))
            return false;

        if (ent.Comp.Blacklist is { } blacklist && MatchesPrototype(blacklist, plantProto))
            return false;

        var attempt = new CEPlanterPlantAttemptEvent(plantProto);
        RaiseLocalEvent(ent, ref attempt);
        if (attempt.CancelReason is { } cancelReason)
        {
            reason = cancelReason;
            return false;
        }

        if (!_container.TryGetContainer(ent, ent.Comp.Slot, out var container) || container.ContainedEntities.Count == 0)
            return true;

        // Whatever is worn in the slot has to be taken off first
        if (_inventory.TryGetSlot(ent, ent.Comp.Slot, out _) && _inventory.CanUnequip(user, ent, ent.Comp.Slot, out _))
            return true;

        reason = "ce-planter-blocked";
        return false;
    }

    [SubscribeLocalEvent]
    private void OnInteractUsing(Entity<CEPlanterComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !TryGetSeedPlant(args.Used, out var plantProto))
            return;

        // Handled even on failure, so the click doesn't fall through to planting into the tile below
        args.Handled = true;

        if (!CanPlant(ent, args.User, plantProto, out var reason))
        {
            _popup.PopupEntity(Loc.GetString(reason), ent, args.User);
            return;
        }

        var self = args.User == ent.Owner;
        var doAfterArgs = new DoAfterArgs(EntityManager,
            args.User,
            self ? ent.Comp.PlantSelfDelay : ent.Comp.PlantDelay,
            new CEPlanterPlantDoAfterEvent(),
            ent,
            target: ent,
            used: args.Used)
        {
            BreakOnDamage = true,
            BreakOnMove = true,
            NeedHand = true,
        };

        if (!_doAfter.TryStartDoAfter(doAfterArgs) || self || !_net.IsServer)
            return;

        _popup.PopupEntity(
            Loc.GetString("ce-planter-planting-on-you", ("user", Identity.Entity(args.User, EntityManager))),
            ent,
            ent,
            PopupType.LargeCaution);
    }

    [SubscribeLocalEvent]
    private void OnPlantDoAfter(Entity<CEPlanterComponent> ent, ref CEPlanterPlantDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Used is not { } seed)
            return;

        args.Handled = true;

        // Server only: the planted entity changes its set of components, which can't be predicted
        if (_net.IsClient || !TryGetSeedPlant(seed, out var plantProto))
            return;

        if (!CanPlant(ent, args.User, plantProto, out var reason))
        {
            _popup.PopupEntity(Loc.GetString(reason), ent, args.User);
            return;
        }

        if (_container.TryGetContainer(ent, ent.Comp.Slot, out var container)
            && container.ContainedEntities.Count > 0)
        {
            var worn = container.ContainedEntities[0];
            if (!_inventory.TryUnequip(args.User, ent, ent.Comp.Slot, silent: true))
                return;

            // Attached clothing such as hoods goes back into its owner by itself
            if (!_container.IsEntityInContainer(worn))
                _hands.PickupOrDrop(ent, worn);
        }

        if (!TryPlant(ent, plantProto.ID, out var plant))
            return;

        if (TryComp<StackComponent>(seed, out var stack) && stack.Count > 1)
            _stack.SetCount((seed, stack), stack.Count - 1);
        else
            QueueDel(seed);

        _audio.PlayPvs(ent.Comp.PlantSound, ent);
        _adminLog.Add(LogType.Construction,
            args.User == ent.Owner ? LogImpact.Low : LogImpact.Medium,
            $"{ToPrettyString(args.User):player} planted {ToPrettyString(plant.Value):entity} into {ToPrettyString(ent):target}");
    }

    private bool TryGetSeedPlant(EntityUid seed, [NotNullWhen(true)] out EntityPrototype? plant)
    {
        plant = null;

        return TryComp<CEPlaceableComponent>(seed, out var placeable)
               && _proto.Resolve(placeable.Prototype, out plant)
               && plant.TryComp<CEPlantComponent>(out _, _compFactory);
    }

    /// <summary>
    /// <see cref="EntityWhitelist"/> check against a prototype, as the plant doesn't exist yet.
    /// Only components and tags are supported.
    /// </summary>
    private bool MatchesPrototype(EntityWhitelist list, EntityPrototype proto)
    {
        if (list.Components != null)
        {
            foreach (var component in list.Components)
            {
                if (proto.Components.ContainsKey(component))
                    return true;
            }
        }

        if (list.Tags != null && proto.TryComp<TagComponent>(out var tags, _compFactory))
        {
            foreach (var tag in tags.Tags)
            {
                if (list.Tags.Contains(tag))
                    return true;
            }
        }

        return false;
    }

    [SubscribeLocalEvent]
    private void OnPlanterVerbs(Entity<CEPlanterComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null)
            return;

        if (!TryGetPlant((ent, ent.Comp), out var plant))
            return;

        if (_farming.TryGetUprootVerb(plant.Value, args.User, out var verb))
            args.Verbs.Add(verb);
    }

    [SubscribeLocalEvent]
    private void OnForwardInteractUsing(Entity<CEPlanterForwardInteractComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !TryGetPlant(ent.Owner, out var plant))
            return;

        args.Handled = _interaction.InteractUsing(args.User, args.Used, plant.Value, args.ClickLocation);
    }

    [SubscribeLocalEvent]
    private void OnForwardExamine(Entity<CEPlanterForwardInteractComponent> ent, ref ExaminedEvent args)
    {
        if (!TryGetPlant(ent.Owner, out var plant))
            return;

        args.PushMarkup(Loc.GetString("ce-planter-examine", ("plant", Name(plant.Value))));
        RaiseLocalEvent(plant.Value, args);
    }

    [SubscribeLocalEvent]
    private void OnStripSlotUse(Entity<CEStripToolUsableComponent> ent, ref CEStripSlotUseEvent args)
    {
        if (!_hands.TryGetActiveItem(args.User, out var held))
            return;

        args.Handled = true;
        _interaction.InteractUsing(args.User, held.Value, ent, Transform(ent).Coordinates);
    }
}
