using Content.Server.CrewManifest;
using Content.Server.Station.Systems;
using Content.Shared._CE.ResidentRegistry;
using Content.Shared.CartridgeLoader.Cartridges;
using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Components;
using Content.Shared.StationRecords.Events;
using Robust.Server.GameObjects;

namespace Content.Server._CE.ResidentRegistry;

public sealed partial class CEResidentRegistrySystem : EntitySystem
{
    [Dependency] private CrewManifestSystem _crewManifest = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    [SubscribeLocalEvent]
    private void OnBoundUIOpened(Entity<CEResidentRegistryComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdateUi(ent);
    }

    // The crew manifest system rebuilds its cache on these events, so the registries must react after it.
    [SubscribeLocalEvent(after: [typeof(CrewManifestSystem)])]
    private void OnRecordCreated(ref GeneralRecordCreatedEvent args)
    {
        UpdateOpenedUis();
    }

    [SubscribeLocalEvent(after: [typeof(CrewManifestSystem)])]
    private void OnRecordModified(ref RecordModifiedEvent args)
    {
        UpdateOpenedUis();
    }

    [SubscribeLocalEvent(after: [typeof(CrewManifestSystem)])]
    private void OnRecordRemoved(ref RecordRemovedEvent args)
    {
        UpdateOpenedUis();
    }

    private void UpdateOpenedUis()
    {
        var query = EntityQueryEnumerator<CEResidentRegistryComponent>();
        while (query.MoveNext(out var uid, out var registry))
        {
            if (_ui.IsUiOpen(uid, CEResidentRegistryUiKey.Key))
                UpdateUi((uid, registry));
        }
    }

    private void UpdateUi(Entity<CEResidentRegistryComponent> ent)
    {
        var (name, entries) = GetStation(ent) is { } station
            ? _crewManifest.GetCrewManifest(station)
            : (string.Empty, null);

        _ui.SetUiState(ent.Owner, CEResidentRegistryUiKey.Key, new CrewManifestUiState(name, entries));
    }

    /// <summary>
    ///     A registry built away from the city grids still shows the city manifest.
    /// </summary>
    private EntityUid? GetStation(EntityUid registry)
    {
        if (_station.GetOwningStation(registry) is { } owning && HasComp<StationRecordsComponent>(owning))
            return owning;

        var query = EntityQueryEnumerator<StationRecordsComponent>();
        return query.MoveNext(out var station, out _) ? station : null;
    }
}
