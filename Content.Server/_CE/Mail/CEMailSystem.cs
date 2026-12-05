using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Content.Server._CE.CrewManifest;
using Content.Server.Station.Systems;
using Content.Shared._CE.Mail;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Item;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Paper;
using Content.Shared.Popups;
using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Components;
using Content.Shared.StationRecords.Events;
using Content.Shared.StationRecords.Systems;
using Content.Shared.Storage.EntitySystems;
using Content.Shared.Tools.Components;
using Content.Shared.Whitelist;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Mail;

/// <summary>
///     The city mail: parcels sent between residents and letters sent by the game.
/// </summary>
public sealed partial class CEMailSystem : EntitySystem
{
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private PaperSystem _paper = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedItemSystem _item = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStorageSystem _storage = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StationRecordsSystem _stationRecords = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private static readonly EntProtoId LetterPrototype = "CEImperialLetter";

    /// <summary>
    ///     Sends an imperial letter to the character behind a city record.
    /// </summary>
    /// <param name="recipient">The record of the addressee.</param>
    /// <param name="content">Text of the letter, already localized.</param>
    /// <param name="title">Name of the letter item, already localized. The prototype name if null.</param>
    /// <returns>False if the record is gone or has no character behind it.</returns>
    public bool TrySendLetter(StationRecordKey recipient, string content, string? title = null)
    {
        if (!TryGetRecipient(recipient, out var mindId))
            return false;

        var letter = Spawn(LetterPrototype, new EntityCoordinates(EnsureStorageMap(), Vector2.Zero));
        _paper.SetContent(letter, content);
        if (title != null)
            _metaData.SetEntityName(letter, title);

        AddParcel(mindId, letter);
        return true;
    }

    /// <summary>
    ///     Sends an existing entity, to the character behind a city record.
    /// </summary>
    /// <returns>False if the record is gone or has no character behind it, the parcel is left untouched then.</returns>
    public bool TrySendParcel(StationRecordKey recipient, EntityUid parcel)
    {
        if (!TryGetRecipient(recipient, out var mindId))
            return false;

        _transform.SetCoordinates(parcel, GetStorageCoordinates());
        AddParcel(mindId, parcel);
        return true;
    }

    /// <summary>
    ///     True if a letter or a parcel for this record would find a character.
    /// </summary>
    public bool CanReach(StationRecordKey recipient)
    {
        return TryGetRecipient(recipient, out _);
    }

    /// <summary>
    ///     Where parcels wait. Spawn items for <see cref="TrySendParcel"/> here.
    /// </summary>
    public EntityCoordinates GetStorageCoordinates()
    {
        return new EntityCoordinates(EnsureStorageMap(), Vector2.Zero);
    }

    [SubscribeLocalEvent]
    private void OnInteractHand(Entity<CEMailboxComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        if (!TryTakeParcel(ent, args.User))
            _popup.PopupEntity(Loc.GetString("ce-mailbox-nothing"), ent, args.User);
    }

    [SubscribeLocalEvent]
    private void OnInteractUsing(Entity<CEMailboxComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        if (!CanSend(ent, args.Used))
        {
            // Tools unanchor and pack the mailbox, no need to complain about them.
            if (!HasComp<ToolComponent>(args.Used))
                _popup.PopupEntity(Loc.GetString("ce-mailbox-does-not-fit"), ent, args.User);

            return;
        }

        args.Handled = _ui.TryOpenUi(ent.Owner, CEMailboxUiKey.Key, args.User);
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<CEMailboxComponent> ent, ref ExaminedEvent args)
    {
        var count = TryGetQueue(args.Examiner, out var queue) ? queue.Value.Comp.Parcels.Count : 0;

        args.PushMarkup(count == 0
            ? Loc.GetString("ce-mailbox-examine-empty")
            : Loc.GetString("ce-mailbox-examine-parcels", ("count", count)));
    }

    [SubscribeLocalEvent]
    private void OnBoundUIOpened(Entity<CEMailboxComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdateUi(ent);
    }

    [SubscribeLocalEvent]
    private void OnSend(Entity<CEMailboxComponent> ent, ref CEMailboxSendMessage args)
    {
        var user = args.Actor;
        if (!TryGetEntity(args.Item, out var item) ||
            !_hands.IsHolding(user, item.Value) ||
            !CanSend(ent, item.Value))
        {
            return;
        }

        if (GetStation(ent) is not { } station ||
            !TryGetRecipient(new StationRecordKey(args.RecordId, station), out var mindId) ||
            _mind.TryGetMind(user, out var userMind, out _) && userMind == mindId)
        {
            _popup.PopupEntity(Loc.GetString("ce-mailbox-no-recipient"), ent, user);
            UpdateUi(ent);
            return;
        }

        if (!_hands.TryDrop(user, item.Value, doDropInteraction: false))
            return;

        // Sent before the item leaves, so everyone around still receives the animation.
        _storage.PlayPickupAnimation(item.Value,
            Transform(user).Coordinates,
            Transform(ent).Coordinates,
            Transform(item.Value).LocalRotation);
        _transform.SetCoordinates(item.Value, new EntityCoordinates(EnsureStorageMap(), Vector2.Zero));
        AddParcel(mindId, item.Value);

        _audio.PlayPredicted(ent.Comp.SendSound, ent, user);
        _popup.PopupEntity(Loc.GetString("ce-mailbox-sent"), ent, user);
        _ui.CloseUi(ent.Owner, CEMailboxUiKey.Key, user);

        _adminLog.Add(LogType.Action,
            LogImpact.Low,
            $"{ToPrettyString(user):player} mailed {ToPrettyString(item.Value):entity} to {ToPrettyString(mindId):target}");
    }

    [SubscribeLocalEvent]
    private void OnRecordCreated(ref GeneralRecordCreatedEvent args)
    {
        UpdateOpenedUis();
    }

    [SubscribeLocalEvent]
    private void OnRecordModified(ref RecordModifiedEvent args)
    {
        UpdateOpenedUis();
    }

    [SubscribeLocalEvent]
    private void OnRecordRemoved(ref RecordRemovedEvent args)
    {
        UpdateOpenedUis();
    }

    [SubscribeLocalEvent]
    private void OnRecordReassigned(ref CECharacterRecordReassignedEvent args)
    {
        if (!TryComp<CEMailQueueComponent>(args.OldMind, out var oldQueue) || oldQueue.Parcels.Count == 0)
            return;

        var queue = EnsureComp<CEMailQueueComponent>(args.NewMind);
        queue.Parcels.InsertRange(0, oldQueue.Parcels);
        oldQueue.Parcels.Clear();

        UpdateIndicator((args.OldMind, oldQueue));
        UpdateIndicator((args.NewMind, queue));
    }

    [SubscribeLocalEvent]
    private void OnMindGotAdded(Entity<CEMailQueueComponent> ent, ref MindGotAddedEvent args)
    {
        UpdateIndicator(ent);
    }

    [SubscribeLocalEvent]
    private void OnMindGotRemoved(Entity<CEMailQueueComponent> ent, ref MindGotRemovedEvent args)
    {
        RemComp<CEMailPendingComponent>(args.Container);
    }

    private bool CanSend(Entity<CEMailboxComponent> ent, EntityUid item)
    {
        return TryComp<ItemComponent>(item, out var itemComp) &&
               _item.GetSizePrototype(itemComp.Size) <= _item.GetSizePrototype(ent.Comp.MaxItemSize) &&
               _whitelist.IsWhitelistPass(ent.Comp.Whitelist, item);
    }

    private void AddParcel(EntityUid mindId, EntityUid parcel)
    {
        var queue = EnsureComp<CEMailQueueComponent>(mindId);
        queue.Parcels.Add(parcel);
        UpdateIndicator((mindId, queue));
    }

    /// <summary>
    ///     Puts the oldest parcel of the user's character into their empty active hand.
    /// </summary>
    private bool TryTakeParcel(Entity<CEMailboxComponent> mailbox, EntityUid user)
    {
        if (!TryGetQueue(user, out var queue) || _hands.GetActiveItem(user) != null)
            return false;

        var parcels = queue.Value.Comp.Parcels;
        parcels.RemoveAll(uid => TerminatingOrDeleted(uid));

        if (parcels.Count == 0)
        {
            UpdateIndicator(queue.Value);
            return false;
        }

        var parcel = parcels[0];
        var rotation = Transform(parcel).LocalRotation;
        _transform.SetCoordinates(parcel, Transform(user).Coordinates);

        if (!_hands.TryPickup(user, parcel, animate: false))
        {
            _transform.SetCoordinates(parcel, new EntityCoordinates(EnsureStorageMap(), Vector2.Zero));
            return false;
        }

        parcels.RemoveAt(0);
        UpdateIndicator(queue.Value);

        _storage.PlayPickupAnimation(parcel,
            Transform(mailbox).Coordinates,
            Transform(user).Coordinates,
            rotation);
        _audio.PlayPvs(mailbox.Comp.TakeSound, mailbox);

        _adminLog.Add(LogType.Action,
            LogImpact.Low,
            $"{ToPrettyString(user):player} collected {ToPrettyString(parcel):entity} from the mail");
        return true;
    }

    private bool TryGetQueue(EntityUid user, [NotNullWhen(true)] out Entity<CEMailQueueComponent>? queue)
    {
        queue = null;
        if (!_mind.TryGetMind(user, out var mindId, out _) || !TryComp<CEMailQueueComponent>(mindId, out var comp))
            return false;

        queue = (mindId, comp);
        return true;
    }

    private void UpdateIndicator(Entity<CEMailQueueComponent> queue)
    {
        if (!TryComp<MindComponent>(queue, out var mind) || mind.OwnedEntity is not { } body)
            return;

        if (queue.Comp.Parcels.Count > 0)
            EnsureComp<CEMailPendingComponent>(body);
        else
            RemComp<CEMailPendingComponent>(body);
    }

    private bool TryGetRecipient(StationRecordKey key, out EntityUid mindId)
    {
        mindId = default;
        if (TerminatingOrDeleted(key.OriginStation) ||
            !_stationRecords.TryGetRecord<GeneralStationRecord>(key, out _))
        {
            return false;
        }

        var query = EntityQueryEnumerator<CECharacterRecordComponent>();
        while (query.MoveNext(out var uid, out var record))
        {
            var recordKey = record.Record;
            if (!recordKey.Equals(key))
                continue;

            mindId = uid;
            return true;
        }

        return false;
    }

    private void UpdateOpenedUis()
    {
        var query = EntityQueryEnumerator<CEMailboxComponent>();
        while (query.MoveNext(out var uid, out var mailbox))
        {
            if (_ui.IsUiOpen(uid, CEMailboxUiKey.Key))
                UpdateUi((uid, mailbox));
        }
    }

    private void UpdateUi(Entity<CEMailboxComponent> ent)
    {
        var ownRecords = new Dictionary<NetEntity, uint>();

        foreach (var actor in _ui.GetActors(ent.Owner, CEMailboxUiKey.Key))
        {
            if (_mind.TryGetMind(actor, out var mindId, out _) &&
                TryComp<CECharacterRecordComponent>(mindId, out var ownRecord))
            {
                ownRecords[GetNetEntity(actor)] = ownRecord.Record.Id;
            }
        }

        var recipients = GetStation(ent) is { } station ? GetRecipients(station) : new List<CEMailRecipient>();
        _ui.SetUiState(ent.Owner, CEMailboxUiKey.Key, new CEMailboxUiState(recipients, ownRecords));
    }

    /// <summary>
    ///     Every resident of the station a letter can reach, that is, who has a character.
    /// </summary>
    public List<CEMailRecipient> GetRecipients(EntityUid station)
    {
        var recipients = new List<CEMailRecipient>();
        var addressable = new HashSet<StationRecordKey>();
        var query = EntityQueryEnumerator<CECharacterRecordComponent>();
        while (query.MoveNext(out _, out var characterRecord))
        {
            addressable.Add(characterRecord.Record);
        }

        foreach (var (id, record) in _stationRecords.GetRecordsOfType<GeneralStationRecord>(station))
        {
            if (addressable.Contains(new StationRecordKey(id, station)))
                recipients.Add(new CEMailRecipient(id, record.Name, record.JobTitle, record.JobIcon));
        }

        return recipients;
    }

    /// <summary>
    ///     A mailbox built away from the city grids still reaches the city residents.
    /// </summary>
    public EntityUid? GetStation(EntityUid mailbox)
    {
        if (_station.GetOwningStation(mailbox) is { } owning && HasComp<StationRecordsComponent>(owning))
            return owning;

        var query = EntityQueryEnumerator<StationRecordsComponent>();
        return query.MoveNext(out var station, out _) ? station : null;
    }

    private EntityUid EnsureStorageMap()
    {
        // The map is paused, so the regular query would skip it.
        var query = AllEntityQuery<CEMailStorageMapComponent>();
        if (query.MoveNext(out var existing, out _))
            return existing;

        var mapUid = _map.CreateMap();
        _map.SetPaused(mapUid, true);
        _metaData.SetEntityName(mapUid, Loc.GetString("ce-mail-storage-map-name"));
        AddComp<CEMailStorageMapComponent>(mapUid);
        return mapUid;
    }
}
