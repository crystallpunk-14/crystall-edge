using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Shared._CE.Traces;

public sealed partial class CETraceSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    [Dependency] private EntityQuery<CETraceComponent> _traceQuery = default!;
    [Dependency] private EntityQuery<CETraceAuthorComponent> _authorQuery = default!;
    [Dependency] private EntityQuery<MapGridComponent> _gridQuery = default!;

    private static readonly EntProtoId TileCarrierProto = "CETraceTile";

    private static readonly TimeSpan SweepInterval = TimeSpan.FromSeconds(10);

    private TimeSpan _nextSweep;

    // Reusable buffers, cleared before every use.
    private readonly List<Entity<CETraceComponent>> _expired = new();
    private readonly List<ProtoId<CETraceMarkPrototype>> _marks = new();
    private readonly List<CETraceMarkCategory> _categories = new();

    public override void Update(float frameTime)
    {
        if (_net.IsClient || _timing.CurTime < _nextSweep)
            return;

        _nextSweep = _timing.CurTime + SweepInterval;
        RemoveExpired();
    }

    /// <summary>
    /// Leaves a trace of the kind on the floor tile: on its invisible carrier, created if the tile has none.
    /// </summary>
    public void LeaveTraceAt(ProtoId<CETraceKindPrototype> kind, EntityCoordinates coords, EntityUid? author, TimeSpan? expires = null, string? subject = null)
    {
        if (_net.IsClient)
            return;

        var map = _transform.ToMapCoordinates(coords);
        if (!TryGetGrid(coords, map, out var grid))
            return;

        var tile = _map.CoordinatesToTile(grid, grid, coords);

        var carrier = FindTileCarrier(grid, tile) ?? SpawnTileCarrier(_map.GridTileToLocal(grid, grid, tile));
        if (carrier == null)
            return;

        LeaveTraceOn(kind, carrier.Value, author, expires, subject);
    }

    /// <summary>
    /// Leaves a trace of the kind on the entity itself: a stain, a puddle, a weapon, a person.
    /// </summary>
    public void LeaveTraceOn(ProtoId<CETraceKindPrototype> kind, EntityUid carrier, EntityUid? author, TimeSpan? expires = null, string? subject = null)
    {
        if (_net.IsClient)
            return;

        if (!_proto.TryIndex(kind, out var proto))
        {
            Log.Error($"Unknown trace kind {kind}");
            return;
        }

        var comp = EnsureComp<CETraceComponent>(carrier);
        EnsureComp<CETraceMarkerComponent>(carrier);

        expires ??= proto.Lifetime == null ? null : _timing.CurTime + proto.Lifetime.Value;

        var record = FindRecord(comp, kind, subject);
        if (record == null)
        {
            record = new CETraceRecord { Kind = kind, Subject = subject, Expires = expires };
            comp.Records.Add(record);
        }
        else if (record.Expires != null)
        {
            // A repeat without an end makes an expiring record permanent, and an expiry never shrinks.
            record.Expires = expires == null ? null : TimeSpan.FromTicks(Math.Max(record.Expires.Value.Ticks, expires.Value.Ticks));
        }

        record.Updated = _timing.CurTime;

        if (author != null && TryPickMark(author.Value, proto.Categories, out var mark))
            AddMark(record, mark, proto.MaxMarks);
    }

    /// <summary>
    /// Removes the record of the kind from the carrier.
    /// </summary>
    public void RemoveTraceFrom(ProtoId<CETraceKindPrototype> kind, EntityUid carrier)
    {
        if (_net.IsClient || !_traceQuery.TryComp(carrier, out var comp))
            return;

        for (var i = comp.Records.Count - 1; i >= 0; i--)
        {
            if (comp.Records[i].Kind == kind)
                comp.Records.RemoveAt(i);
        }

        CleanIfEmpty((carrier, comp));
    }

    /// <summary>
    /// Copies the records of the carrier to the end of <paramref name="into"/>, for a carrier that is about to be deleted.
    /// </summary>
    public void TakeRecords(EntityUid carrier, List<CETraceRecord> into)
    {
        if (_traceQuery.TryComp(carrier, out var comp))
            into.AddRange(comp.Records);
    }

    /// <summary>
    /// Merges the records into the carrier: the same kind piles its marks up, a new kind is added.
    /// </summary>
    public void AddRecords(EntityUid carrier, List<CETraceRecord> records)
    {
        if (_net.IsClient || records.Count == 0)
            return;

        var comp = EnsureComp<CETraceComponent>(carrier);
        EnsureComp<CETraceMarkerComponent>(carrier);

        foreach (var incoming in records)
        {
            var record = FindRecord(comp, incoming.Kind, incoming.Subject);
            if (record == null)
            {
                comp.Records.Add(incoming);
                continue;
            }

            var maxMarks = _proto.TryIndex(incoming.Kind, out var proto) ? proto.MaxMarks : 3;

            // The fresher marks go last.
            if (incoming.Updated >= record.Updated)
            {
                foreach (var mark in incoming.Marks)
                {
                    AddMark(record, mark, maxMarks);
                }

                record.Updated = incoming.Updated;
            }
            else
            {
                var merged = new List<ProtoId<CETraceMarkPrototype>>(incoming.Marks);
                foreach (var mark in record.Marks)
                {
                    merged.Remove(mark);
                    merged.Add(mark);
                }

                record.Marks.Clear();
                record.Marks.AddRange(merged);
                TrimMarks(record, maxMarks);
            }

            record.Expires = record.Expires == null || incoming.Expires == null
                ? null
                : TimeSpan.FromTicks(Math.Max(record.Expires.Value.Ticks, incoming.Expires.Value.Ticks));
        }
    }

    /// <summary>
    /// Drops expired records. A carrier left without records loses its trace components, or is deleted if it is only a carrier.
    /// </summary>
    public void RemoveExpired()
    {
        var now = _timing.CurTime;

        _expired.Clear();
        var query = EntityQueryEnumerator<CETraceComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            for (var i = comp.Records.Count - 1; i >= 0; i--)
            {
                if (comp.Records[i].Expires is { } expires && expires <= now)
                    comp.Records.RemoveAt(i);
            }

            if (comp.Records.Count == 0)
                _expired.Add((uid, comp));
        }

        foreach (var carrier in _expired)
        {
            CleanIfEmpty(carrier);
        }

        _expired.Clear();
    }

    private void CleanIfEmpty(Entity<CETraceComponent> carrier)
    {
        if (carrier.Comp.Records.Count > 0)
            return;

        if (carrier.Comp.DeleteWhenEmpty)
        {
            QueueDel(carrier);
            return;
        }

        RemComp<CETraceMarkerComponent>(carrier);
        RemComp<CETraceComponent>(carrier);
    }

    /// <summary>
    /// Picks one mark of the entity for a trace that fits the given categories: a random category among those
    /// the entity has marks in, then a random mark in it. Worn footwear replaces the bare feet.
    /// </summary>
    public bool TryPickMark(EntityUid author, List<CETraceMarkCategory> categories, out ProtoId<CETraceMarkPrototype> mark)
    {
        mark = default;
        if (categories.Count == 0)
            return false;

        _marks.Clear();
        var ev = new CECollectTraceMarksEvent();
        RaiseLocalEvent(author, ev);

        var shod = false;
        foreach (var worn in ev.Marks)
        {
            if (_proto.TryIndex(worn, out var proto) && proto.Category == CETraceMarkCategory.Feet)
                shod = true;
        }

        _marks.AddRange(ev.Marks);

        if (_authorQuery.TryComp(author, out var body))
        {
            _marks.AddRange(body.Marks);

            if (!shod)
                _marks.AddRange(body.BareFootMarks);
        }

        _categories.Clear();
        foreach (var candidate in _marks)
        {
            if (!_proto.TryIndex(candidate, out var proto) || !categories.Contains(proto.Category))
                continue;

            if (!_categories.Contains(proto.Category))
                _categories.Add(proto.Category);
        }

        if (_categories.Count == 0)
            return false;

        var category = _random.Pick(_categories);
        for (var i = _marks.Count - 1; i >= 0; i--)
        {
            if (_proto.Index(_marks[i]).Category != category)
                _marks.RemoveAt(i);
        }

        mark = _random.Pick(_marks);
        return true;
    }

    private static CETraceRecord? FindRecord(CETraceComponent comp, ProtoId<CETraceKindPrototype> kind, string? subject)
    {
        foreach (var record in comp.Records)
        {
            if (record.Kind == kind && record.Subject == subject)
                return record;
        }

        return null;
    }

    private static void AddMark(CETraceRecord record, ProtoId<CETraceMarkPrototype> mark, int maxMarks)
    {
        // The newest mark goes last; a repeat of an old one moves it back to the end.
        record.Marks.Remove(mark);
        record.Marks.Add(mark);
        TrimMarks(record, maxMarks);
    }

    private static void TrimMarks(CETraceRecord record, int maxMarks)
    {
        while (record.Marks.Count > maxMarks)
        {
            record.Marks.RemoveAt(0);
        }
    }

    private EntityUid? SpawnTileCarrier(EntityCoordinates coords)
    {
        var uid = Spawn(TileCarrierProto, coords);
        if (_traceQuery.HasComp(uid))
            return uid;

        Log.Error($"{ToPrettyString(uid)} is not a trace carrier: no {nameof(CETraceComponent)}");
        Del(uid);
        return null;
    }

    private EntityUid? FindTileCarrier(Entity<MapGridComponent> grid, Vector2i tile)
    {
        var anchored = _map.GetAnchoredEntitiesEnumerator(grid, grid, tile);
        while (anchored.MoveNext(out var uid))
        {
            if (_traceQuery.TryComp(uid, out var comp) && comp.DeleteWhenEmpty)
                return uid;
        }

        return null;
    }

    private bool TryGetGrid(EntityCoordinates coords, MapCoordinates map, out Entity<MapGridComponent> grid)
    {
        grid = default;

        if (coords.EntityId.IsValid() && _gridQuery.TryComp(coords.EntityId, out var parentGrid))
        {
            grid = (coords.EntityId, parentGrid);
            return true;
        }

        if (map.MapId == MapId.Nullspace || !_map.TryFindGridAt(map, out var gridUid, out var gridComp))
            return false;

        grid = (gridUid, gridComp);
        return true;
    }
}
