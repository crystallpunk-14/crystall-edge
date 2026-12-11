using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Spawners;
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
    [Dependency] private EntityQuery<TimedDespawnComponent> _despawnQuery = default!;
    [Dependency] private EntityQuery<MetaDataComponent> _metaQuery = default!;
    [Dependency] private EntityQuery<MapGridComponent> _gridQuery = default!;

    // Reusable buffers, cleared before every use.
    private readonly List<ProtoId<CETraceMarkPrototype>> _marks = new();
    private readonly List<CETraceMarkCategory> _categories = new();

    /// <summary>
    /// Leaves a trace.
    /// </summary>
    public Entity<CETraceComponent>? LeaveTraceAt(EntProtoId kind, EntityCoordinates coords, EntityUid? author, float? lifetime = null)
    {
        if (_net.IsClient)
            return null;

        var map = _transform.ToMapCoordinates(coords);
        if (!TryGetGrid(coords, map, out var grid))
            return null;

        var tile = _map.CoordinatesToTile(grid, grid, coords);

        var trace = FindOnTile(grid, tile, kind);
        var isNew = trace == null;
        trace ??= SpawnTrace(kind, _map.GridTileToLocal(grid, grid, tile));
        if (trace == null)
            return null;

        Refresh(trace.Value, author, lifetime, isNew);
        return trace;
    }

    /// <summary>
    /// Leaves a trace on entity.
    /// </summary>
    public Entity<CETraceComponent>? LeaveTraceOn(EntProtoId kind, EntityUid parent, EntityUid? author, float? lifetime = null)
    {
        if (_net.IsClient)
            return null;

        var trace = FindOn(parent, kind);
        var isNew = trace == null;
        if (trace == null)
        {
            trace = SpawnTrace(kind, Transform(parent).Coordinates);
            if (trace == null)
                return null;

            _transform.SetParent(trace.Value, parent);
        }

        Refresh(trace.Value, author, lifetime, isNew);
        return trace;
    }

    /// <summary>
    /// Removes the trace.
    /// </summary>
    public void RemoveTraceFrom(EntProtoId kind, EntityUid parent)
    {
        if (FindOn(parent, kind) is { } trace)
            QueueDel(trace);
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

    private void Refresh(Entity<CETraceComponent> trace, EntityUid? author, float? lifetime, bool isNew)
    {
        trace.Comp.Updated = _timing.CurTime;

        if (author != null && TryPickMark(author.Value, trace.Comp.Categories, out var mark))
        {
            // The newest mark goes last; a repeat of an old one moves it back to the end.
            trace.Comp.Marks.Remove(mark);
            trace.Comp.Marks.Add(mark);

            while (trace.Comp.Marks.Count > trace.Comp.MaxMarks)
            {
                trace.Comp.Marks.RemoveAt(0);
            }
        }

        var newLifetime = lifetime ?? trace.Comp.Lifetime;

        if (isNew)
        {
            if (newLifetime != null)
                AddComp(trace, new TimedDespawnComponent { Lifetime = newLifetime.Value });

            return;
        }

        // A trace that never expires stays that way, and a repeat without a lifetime makes an expiring one permanent.
        if (!_despawnQuery.TryComp(trace, out var despawn))
            return;

        if (newLifetime == null)
            RemComp<TimedDespawnComponent>(trace);
        else
            despawn.Lifetime = Math.Max(despawn.Lifetime, newLifetime.Value);
    }

    private Entity<CETraceComponent>? SpawnTrace(EntProtoId kind, EntityCoordinates coords)
    {
        var uid = Spawn(kind, coords);
        if (_traceQuery.TryComp(uid, out var comp))
            return (uid, comp);

        Log.Error($"{ToPrettyString(uid)} is not a trace kind: no {nameof(CETraceComponent)}");
        Del(uid);
        return null;
    }

    private Entity<CETraceComponent>? FindOnTile(Entity<MapGridComponent> grid, Vector2i tile, EntProtoId kind)
    {
        var anchored = _map.GetAnchoredEntitiesEnumerator(grid, grid, tile);
        while (anchored.MoveNext(out var uid))
        {
            if (_traceQuery.TryComp(uid, out var comp) && IsKind(uid.Value, kind))
                return (uid.Value, comp);
        }

        return null;
    }

    private Entity<CETraceComponent>? FindOn(EntityUid parent, EntProtoId kind)
    {
        var children = Transform(parent).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (_traceQuery.TryComp(child, out var comp) && IsKind(child, kind))
                return (child, comp);
        }

        return null;
    }

    private bool IsKind(EntityUid uid, EntProtoId kind)
    {
        return _metaQuery.TryComp(uid, out var meta) && meta.EntityPrototype?.ID == kind.Id;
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
