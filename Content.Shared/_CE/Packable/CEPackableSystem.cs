using Content.Shared.Administration.Logs;
using Content.Shared.Construction;
using Content.Shared.Database;
using Content.Shared.Destructible;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Storage;
using Content.Shared.Storage.EntitySystems;
using Content.Shared.Tools.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Serialization;

namespace Content.Shared._CE.Packable;

/// <summary>
/// Packs <see cref="CEPackableComponent"/> structures back into items. Nothing of the structure's state survives,
/// whatever it stored is dropped.
/// </summary>
public sealed partial class CEPackableSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedToolSystem _tool = default!;

    // Before storage, so the tool packs the structure instead of being put inside it.
    [SubscribeLocalEvent(before: [typeof(SharedStorageSystem)])]
    private void OnInteractUsing(Entity<CEPackableComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        foreach (var quality in ent.Comp.Qualities)
        {
            if (!_tool.HasQuality(args.Used, quality))
                continue;

            args.Handled = _tool.UseTool(args.Used,
                args.User,
                ent,
                (float) ent.Comp.Delay.TotalSeconds,
                quality,
                new CEPackDoAfterEvent());
            return;
        }
    }

    [SubscribeLocalEvent]
    private void OnPackDoAfter(Entity<CEPackableComponent> ent, ref CEPackDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;

        // Spawned and deleted on the server only: predicting it would flicker.
        if (_net.IsClient || TerminatingOrDeleted(ent))
            return;

        DropContents(ent);

        for (var i = 0; i < ent.Comp.Count; i++)
        {
            SpawnNextToOrDrop(ent.Comp.Result, ent);
        }

        _adminLog.Add(LogType.Construction, LogImpact.Low,
            $"{ToPrettyString(args.User):player} packed {ToPrettyString(ent):entity}");
        QueueDel(ent);
    }

    [SubscribeLocalEvent]
    private void OnDestruction(Entity<CEPackableComponent> ent, ref DestructionEventArgs args)
    {
        DropContents(ent);
    }

    private void DropContents(EntityUid uid)
    {
        if (TryComp<StorageComponent>(uid, out var storage))
            _container.EmptyContainer(storage.Container);

        // Upstream systems drop their contents on this: material storage, item slots, straps.
        RaiseLocalEvent(uid, new MachineDeconstructedEvent());
    }
}

[Serializable, NetSerializable]
public sealed partial class CEPackDoAfterEvent : SimpleDoAfterEvent;
