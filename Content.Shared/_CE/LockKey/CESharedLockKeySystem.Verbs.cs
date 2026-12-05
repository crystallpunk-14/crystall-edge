using Content.Shared._CE.InteractionParticle;
using Content.Shared._CE.LockKey.Components;
using Content.Shared.Examine;
using Content.Shared.Inventory;
using Content.Shared.Storage;
using Content.Shared.Verbs;

namespace Content.Shared._CE.LockKey;

public abstract partial class CESharedLockKeySystem
{
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private CEInteractionParticleSystem _interactionParticle = default!;

    private const string BeltSlot = "belt";

    private void VerbsInit()
    {
    }

    [SubscribeLocalEvent]
    private void GetKeysVerbs(Entity<CEKeyComponent> key, ref GetVerbsEvent<UtilityVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess)
            return;

        if (!_lockQuery.TryComp(args.Target, out var lockComp))
            return;

        if (!_ceLockQuery.TryComp(args.Target, out var ceLockComponent))
            return;

        var target = args.Target;
        var user = args.User;

        var verb = new UtilityVerb
        {
            Act = () =>
            {
                UseKeyOnLock(user, new Entity<CELockComponent>(target, ceLockComponent), key);
            },
            IconEntity = GetNetEntity(key),
            Text = Loc.GetString(
                lockComp.Locked ? "ce-lock-verb-use-key-text-open" : "ce-lock-verb-use-key-text-close",
                ("item", MetaData(args.Target).EntityName)),
            Message = Loc.GetString("ce-lock-verb-use-key-message", ("item", MetaData(args.Target).EntityName)),
        };

        args.Verbs.Add(verb);
    }

    // Lets a key ring worn on the belt toggle locks without being taken into hands.
    [SubscribeLocalEvent]
    private void GetBeltKeyRingVerbs(Entity<CELockComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || !args.CanComplexInteract || args.Hands == null)
            return;

        if (!_lockQuery.TryComp(ent, out var lockComp))
            return;

        if (!_inventory.TryGetSlotEntity(args.User, BeltSlot, out var belt))
            return;

        if (!HasComp<CEKeyRingComponent>(belt) || !TryComp<StorageComponent>(belt, out var storage))
            return;

        var user = args.User;
        var ring = belt.Value;
        args.Verbs.Add(new AlternativeVerb
        {
            Act = () =>
            {
                // Lets bystanders see that the key ring was used straight from the belt.
                _interactionParticle.Play(user, ring);
                UseKeyRingOnLock(user, ent, storage);
            },
            IconEntity = GetNetEntity(ring),
            Text = Loc.GetString(lockComp.Locked ? "toggle-lock-verb-unlock" : "toggle-lock-verb-lock"),
        });
    }

    [SubscribeLocalEvent]
    private void OnKeyRingExamine(Entity<CEKeyRingComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("ce-lock-examine-keyring-belt"));
    }
}
