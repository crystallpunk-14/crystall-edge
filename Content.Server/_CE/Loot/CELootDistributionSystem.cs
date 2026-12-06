using System.Numerics;
using Content.Server._CE.ZLevels.Core;
using Content.Server.Station.Events;
using Content.Server.Station.Systems;
using Content.Server.Storage.EntitySystems;
using Content.Shared._CE.Loot;
using Content.Shared._CE.Loot.Components;
using Content.Shared.EntityTable;
using Content.Shared.Storage;
using Content.Shared.Storage.Components;
using Content.Shared.Storage.EntitySystems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._CE.Loot;

/// <summary>
/// Distributes loot groups across the receivers of a station once, when the station is initialized.
/// </summary>
public sealed partial class CELootDistributionSystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private EntityTableSystem _entityTable = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private StorageSystem _storage = default!;
    [Dependency] private SharedEntityStorageSystem _entityStorage = default!;

    /// <summary>
    /// Runs after z-levels are loaded, so receivers of every station level are found.
    /// The map is still paused here, so paused entities are included.
    /// </summary>
    [SubscribeLocalEvent(after: [typeof(CEZLevelsSystem)])]
    private void OnStationPostInit(Entity<CEStationLootDistributionComponent> ent, ref StationPostInitEvent args)
    {
        if (ent.Comp.Distributed)
            return;

        ent.Comp.Distributed = true;
        Distribute(ent);
    }

    private void Distribute(Entity<CEStationLootDistributionComponent> station)
    {
        station.Comp.Placed.Clear();
        station.Comp.Lost.Clear();

        var receivers = new List<Entity<CELootReceiverComponent>>();
        var query = AllEntityQuery<CELootReceiverComponent>();
        while (query.MoveNext(out var uid, out var receiver))
        {
            if (_station.GetOwningStation(uid) != station.Owner)
                continue;

            receivers.Add((uid, receiver));
        }

        // Guaranteed items of every group plus whatever other systems want to inject
        var planned = new List<(ProtoId<CELootGroupPrototype> Group, EntProtoId Item)>();
        foreach (var group in _proto.EnumeratePrototypes<CELootGroupPrototype>())
        {
            foreach (var item in _entityTable.GetSpawns(group.Guaranteed))
            {
                planned.Add((group.ID, item));
            }
        }

        var ev = new CEBeforeLootDistributionEvent(station);
        RaiseLocalEvent(station, ev, true);
        planned.AddRange(ev.Injected);

        _random.Shuffle(planned);

        foreach (var (group, item) in planned)
        {
            if (TryPlaceGuaranteed(receivers, group, item))
            {
                Increment(station.Comp.Placed, group);
                continue;
            }

            Increment(station.Comp.Lost, group);
            Log.Error($"Loot group {group} has no free receiver on station {ToPrettyString(station)}, {item} was not placed.");
        }

        _random.Shuffle(receivers);
        foreach (var receiver in receivers)
        {
            TopUp(station, receiver);
        }
    }

    private bool TryPlaceGuaranteed(
        List<Entity<CELootReceiverComponent>> receivers,
        ProtoId<CELootGroupPrototype> group,
        EntProtoId item)
    {
        // Receivers that refused this item (full or the item does not fit), so other receivers get a try
        var refused = new HashSet<EntityUid>();

        while (true)
        {
            var weights = new Dictionary<Entity<CELootReceiverComponent>, float>();
            foreach (var receiver in receivers)
            {
                if (refused.Contains(receiver.Owner) || !receiver.Comp.Weights.TryGetValue(group, out var weight) || weight <= 0)
                    continue;

                // The more a receiver already got, the less likely it is to get the next one
                weights[receiver] = weight / (1 + receiver.Comp.Count);
            }

            if (weights.Count == 0)
                return false;

            var chosen = Pick(weights);
            if (TryPlace(chosen, item))
                return true;

            refused.Add(chosen.Owner);
        }
    }

    private void TopUp(
        Entity<CEStationLootDistributionComponent> station,
        Entity<CELootReceiverComponent> receiver)
    {
        var target = receiver.Comp.Fill.Get(_random);
        // Rolls can give nothing or an item that does not fit, so there are more attempts than slots
        var attempts = target * 8;

        while (receiver.Comp.Count < target && attempts-- > 0)
        {
            var groups = new Dictionary<ProtoId<CELootGroupPrototype>, float>();
            foreach (var (group, weight) in receiver.Comp.Weights)
            {
                if (weight > 0 && _proto.Resolve(group, out var groupProto) && groupProto.Endless != null)
                    groups[group] = weight;
            }

            if (groups.Count == 0)
            {
                Log.Warning($"Loot receiver {ToPrettyString(receiver)} has no group with an Endless table, it stays empty.");
                return;
            }

            var picked = Pick(groups);
            var endless = _proto.Index(picked).Endless;

            foreach (var item in _entityTable.GetSpawns(endless))
            {
                // One roll of a group table can give several items, never exceed the requested amount
                if (receiver.Comp.Count >= target)
                    break;

                if (!TryPlace(receiver, item))
                    continue;

                Increment(station.Comp.Placed, picked);
            }
        }
    }

    /// <summary>
    /// Spawns the item on the receiver, inserting it into storage if the receiver is a container.
    /// </summary>
    private bool TryPlace(Entity<CELootReceiverComponent> receiver, EntProtoId item)
    {
        if (receiver.Comp.Capacity is { } capacity && receiver.Comp.Count >= capacity)
            return false;

        var coords = Transform(receiver).Coordinates;
        var isStorage = HasComp<StorageComponent>(receiver);
        var isEntityStorage = TryComp<EntityStorageComponent>(receiver, out var entityStorage);

        // Only loose items are scattered, items inside containers stay at the container
        if (!isStorage && !isEntityStorage)
        {
            var scatter = receiver.Comp.Scatter;
            var offset = receiver.Comp.Offset + new Vector2(_random.NextFloat(-scatter.X, scatter.X), _random.NextFloat(-scatter.Y, scatter.Y));
            coords = coords.Offset(offset);
        }

        var spawned = Spawn(item, coords);

        if (isStorage && !_storage.Insert(receiver, spawned, out _, playSound: false) ||
            isEntityStorage && (!_entityStorage.CanInsert(spawned, receiver, entityStorage) ||
                                !_entityStorage.Insert(spawned, receiver, entityStorage)))
        {
            Del(spawned);
            return false;
        }

        receiver.Comp.Count++;
        return true;
    }

    private T Pick<T>(Dictionary<T, float> weights) where T : notnull
    {
        var total = 0f;
        foreach (var weight in weights.Values)
        {
            total += weight;
        }

        var roll = _random.NextFloat() * total;
        var last = default(T)!;

        foreach (var (item, weight) in weights)
        {
            last = item;
            roll -= weight;
            if (roll <= 0)
                return item;
        }

        return last;
    }

    private static void Increment(Dictionary<ProtoId<CELootGroupPrototype>, int> dict, ProtoId<CELootGroupPrototype> group)
    {
        dict[group] = dict.GetValueOrDefault(group) + 1;
    }
}

/// <summary>
/// Raised on the station right before loot is distributed. Subscribe to add extra items to loot groups for this round.
/// </summary>
public sealed class CEBeforeLootDistributionEvent(EntityUid station) : EntityEventArgs
{
    public EntityUid Station { get; } = station;

    public List<(ProtoId<CELootGroupPrototype> Group, EntProtoId Item)> Injected = new();

    public void Add(ProtoId<CELootGroupPrototype> group, EntProtoId item)
    {
        Injected.Add((group, item));
    }
}
