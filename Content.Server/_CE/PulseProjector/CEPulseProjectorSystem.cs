using Content.Server._CE.CrewManifest;
using Content.Shared._CE.Chancery;
using Content.Shared._CE.Character;
using Content.Shared._CE.EntityEffect;
using Content.Shared._CE.PulseProjector;
using Content.Shared._CE.ZLevels.Core.EntitySystems;
using Robust.Server.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.Server._CE.PulseProjector;

public sealed partial class CEPulseProjectorSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private CECharacterSystem _character = default!;
    [Dependency] private CECrewManifestSystem _manifest = default!;
    [Dependency] private CESharedZLevelsSystem _zLevels = default!;
    [Dependency] private EntityQuery<CEPulseMarkerComponent> _markerQuery = default!;

    [SubscribeLocalEvent]
    private void OnBoundUIOpened(Entity<CEPulseProjectorComponent> ent, ref BoundUIOpenedEvent args)
    {
        var blips = FilterByIsland(ent, CollectBodies());
        _ui.SetUiState(ent.Owner, CEPulseProjectorUiKey.Key, new CEPulseProjectorBoundUserInterfaceState(blips));
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _timing.CurTime;
        List<(EntityUid Map, CEPulseBlip Blip)>? bodies = null;

        var query = EntityQueryEnumerator<CEPulseProjectorComponent>();
        while (query.MoveNext(out var uid, out var projector))
        {
            if (curTime < projector.NextUpdate)
                continue;

            projector.NextUpdate = curTime + projector.UpdateInterval;

            // The scan is shared between all projectors within one tick.
            bodies ??= CollectBodies();

            var blips = FilterByIsland(uid, bodies);
            var alert = blips.Exists(b => b.Status is CEPulseStatus.Critical or CEPulseStatus.Dead);

            _appearance.SetData(uid, CEPulseProjectorVisuals.Alert, alert);

            if (_ui.IsUiOpen(uid, CEPulseProjectorUiKey.Key))
                _ui.SetUiState(uid, CEPulseProjectorUiKey.Key, new CEPulseProjectorBoundUserInterfaceState(blips));
        }
    }

    /// <summary>
    /// Keeps only the dots on the projector's map or on another z-level of it.
    /// </summary>
    private List<CEPulseBlip> FilterByIsland(EntityUid projector, List<(EntityUid Map, CEPulseBlip Blip)> bodies)
    {
        var blips = new List<CEPulseBlip>();

        if (Transform(projector).MapUid is not { } projectorMap)
            return blips;

        var hasNetwork = _zLevels.TryGetMapNetwork(projectorMap, out var network);

        foreach (var (map, blip) in bodies)
        {
            if (map == projectorMap || hasNetwork && network.Comp.ZLevelByEntity.ContainsKey(map))
                blips.Add(blip);
        }

        return blips;
    }

    /// <summary>
    /// An entity with a pulse marker is shown only by its marker, everyone else only by the city registry.
    /// </summary>
    private List<(EntityUid Map, CEPulseBlip Blip)> CollectBodies()
    {
        var result = new List<(EntityUid Map, CEPulseBlip Blip)>();

        var residents = EntityQueryEnumerator<CECharacterComponent>();
        while (residents.MoveNext(out var mind, out var character))
        {
            if (character.Body is not { } body ||
                _markerQuery.HasComp(body) ||
                HasComp<CEDeclaredDeadComponent>(mind) ||
                !_manifest.TryGetCharacterRecord(mind, out _))
            {
                continue;
            }

            if (TryCreateBlip(body, out var map, out var blip))
                result.Add((map, blip));
        }

        var markers = EntityQueryEnumerator<CEPulseMarkerComponent>();
        while (markers.MoveNext(out var uid, out var marker))
        {
            if (IsActive((uid, marker)) && TryCreateBlip(uid, out var map, out var blip))
                result.Add((map, blip with { Color = marker.Color, Blinks = marker.Blinks, Scale = marker.Scale }));
        }

        return result;
    }

    private bool TryCreateBlip(EntityUid body, out EntityUid map, out CEPulseBlip blip)
    {
        map = default;
        blip = default;

        CEPulseStatus status;
        switch (_character.GetBodyState(body))
        {
            case CEBodyState.Alive:
                status = CEPulseStatus.Alive;
                break;
            case CEBodyState.Critical:
                status = CEPulseStatus.Critical;
                break;
            // A body dissolved by the murk is a shadow husk now, it still counts as dead.
            case CEBodyState.Dead:
            case CEBodyState.Murked:
                status = CEPulseStatus.Dead;
                break;
            default:
                return false;
        }

        if (Transform(body).MapUid is not { } mapUid)
            return false;

        // Map-relative coordinates, so the client can place the dot even if the body is outside its PVS.
        var coords = _transform.ToCoordinates(_transform.GetMapCoordinates(body));

        map = mapUid;
        blip = new CEPulseBlip(GetNetCoordinates(coords), status);
        return true;
    }

    private bool IsActive(Entity<CEPulseMarkerComponent> ent)
    {
        var args = new CEEntityEffectArgs(EntityManager, ent, null, Angle.Zero, 1f, ent, null);
        foreach (var condition in ent.Comp.Conditions)
        {
            if (!condition.Passes(args))
                return false;
        }

        return true;
    }
}
