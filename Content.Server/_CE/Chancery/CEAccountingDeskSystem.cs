using Content.Server._CE.CrewManifest;
using Content.Server._CE.Mail;
using Content.Shared._CE.Chancery;
using Content.Shared._CE.Paper;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Mind;
using Content.Shared.Paper;
using Content.Shared.Popups;
using Content.Shared.Roles;
using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Systems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._CE.Chancery;

/// <summary>
/// The accounting desk: turns a clean sheet in its slot into a form, keeps the settings checked and sends the paper to the chancery.
/// </summary>
public sealed partial class CEAccountingDeskSystem : EntitySystem
{
    [Dependency] private CEChancerySystem _chancery = default!;
    [Dependency] private CECrewManifestSystem _manifest = default!;
    [Dependency] private CEFormSystem _form = default!;
    [Dependency] private CEMailSystem _mail = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private PaperSystem _paper = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private StationRecordsSystem _records = default!;

    [Dependency] private EntityQuery<CEFormComponent> _formQuery = default!;
    [Dependency] private EntityQuery<CEPaperSignaturesComponent> _signaturesQuery = default!;
    [Dependency] private EntityQuery<PaperComponent> _paperQuery = default!;

    [SubscribeLocalEvent]
    private void OnUiOpened(Entity<CEAccountingDeskComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdateUi(ent);
    }

    // Residents come and go, an open window must follow.
    [SubscribeLocalEvent]
    private void OnRecordCreated(ref Content.Shared.StationRecords.Events.GeneralRecordCreatedEvent args)
    {
        UpdateOpenUis();
    }

    [SubscribeLocalEvent]
    private void OnRecordRemoved(ref Content.Shared.StationRecords.Events.RecordRemovedEvent args)
    {
        UpdateOpenUis();
    }

    [SubscribeLocalEvent]
    private void OnPickForm(Entity<CEAccountingDeskComponent> ent, ref CEAccountingDeskPickFormMessage args)
    {
        if (_form.GetDeskPaper(ent) is not { } paper || !_form.IsBlank(paper))
            return;

        if (!_proto.TryIndex(args.Form, out var form))
            return;

        var comp = EnsureComp<CEFormComponent>(paper);
        comp.Form = args.Form;
        comp.Values.Clear();
        Dirty(paper, comp);

        // From now on the paper is what the form says, no hand writes on it.
        if (_paperQuery.TryComp(paper, out var paperComp))
        {
            paperComp.EditingDisabled = true;
            Dirty(paper, paperComp);
        }

        _metaData.SetEntityName(paper, Loc.GetString(form.Name));
        RenderPaper(ent, paper, form, comp);
        _audio.PlayPvs(ent.Comp.SwitchSound, ent);
        UpdateUi(ent);
    }

    // The checklist follows the paper in the slot, a signed paper comes back into it.
    [SubscribeLocalEvent]
    private void OnPaperInserted(Entity<CEAccountingDeskComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        UpdateUi(ent);
    }

    [SubscribeLocalEvent]
    private void OnPaperRemoved(Entity<CEAccountingDeskComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        UpdateUi(ent);
    }

    [SubscribeLocalEvent]
    private void OnReset(Entity<CEAccountingDeskComponent> ent, ref CEAccountingDeskResetMessage args)
    {
        if (_form.GetDeskPaper(ent) is not { } paper ||
            !_formQuery.HasComp(paper) ||
            _form.IsSigned(paper))
        {
            return;
        }

        RemComp<CEFormComponent>(paper);

        if (_paperQuery.TryComp(paper, out var paperComp))
        {
            paperComp.EditingDisabled = false;
            Dirty(paper, paperComp);
        }

        _paper.SetContent(paper, string.Empty);

        if (MetaData(paper).EntityPrototype is { } proto)
            _metaData.SetEntityName(paper, proto.Name);

        _audio.PlayPvs(ent.Comp.SwitchSound, ent);
        UpdateUi(ent);
    }

    [SubscribeLocalEvent]
    private void OnSetField(Entity<CEAccountingDeskComponent> ent, ref CEAccountingDeskSetFieldMessage args)
    {
        if (_form.GetDeskPaper(ent) is not { } paper ||
            !_formQuery.TryComp(paper, out var comp) ||
            _form.IsSigned(paper) ||
            !_proto.TryIndex(comp.Form, out var form) ||
            GetStation(ent) is not { } station)
        {
            return;
        }

        CEFormField? field = null;
        foreach (var candidate in form.Fields)
        {
            if (candidate.Key != args.Key)
                continue;

            field = candidate;
            break;
        }

        if (field == null || !IsValid(field, args.Value, station))
            return;

        comp.Values[args.Key] = args.Value;
        Dirty(paper, comp);
        RenderPaper(ent, paper, form, comp);
        UpdateUi(ent);
    }

    [SubscribeLocalEvent]
    private void OnSend(Entity<CEAccountingDeskComponent> ent, ref CEAccountingDeskSendMessage args)
    {
        // Only forms are accepted: a handwritten paper is just not a paper for the desk.
        if (_form.GetDeskPaper(ent) is not { } paper ||
            !_formQuery.TryComp(paper, out var formComp) ||
            GetStation(ent) is not { } station)
        {
            return;
        }

        var user = args.Actor;
        if (!_mind.TryGetMind(user, out var mindId, out _) || !_manifest.TryGetCharacterRecord(mindId, out var sender))
        {
            _popup.PopupEntity(Loc.GetString("ce-chancery-no-record"), ent, user);
            return;
        }

        var entry = new CEChanceryEntry
        {
            Sender = sender.Value,
            Form = formComp.Form,
            Values = new Dictionary<string, string>(formComp.Values),
        };

        if (_signaturesQuery.TryComp(paper, out var signatures))
        {
            var netStation = GetNetEntity(station);
            foreach (var signature in signatures.Signatures)
            {
                if (signature.Station == netStation)
                    entry.Signed.Add(signature.RecordId);
            }
        }

        if (!_container.TryGetContainer(ent, ent.Comp.PaperSlotId, out var slot))
            return;

        _container.Remove(paper, slot);
        Del(paper);

        EnsureComp<CEChanceryQueueComponent>(station).Entries.Add(entry);

        _audio.PlayPvs(ent.Comp.SendSound, ent);
        _popup.PopupEntity(Loc.GetString("ce-chancery-sent"), ent, user);
        _ui.CloseUi(ent.Owner, CEAccountingDeskUiKey.Key, user);
    }

    private void RenderPaper(Entity<CEAccountingDeskComponent> desk, EntityUid paper, CEFormPrototype form, CEFormComponent comp)
    {
        if (GetStation(desk) is not { } station)
            return;

        var args = _chancery.GetFormArgs(form, comp.Values, station);
        var locArgs = new (string, object)[args.Count];
        var i = 0;
        foreach (var (key, value) in args)
        {
            locArgs[i++] = (key, value);
        }

        _paper.SetContent(paper, Loc.GetString(form.PaperText, locArgs));
    }

    private bool IsValid(CEFormField field, string value, EntityUid station)
    {
        // An empty value clears the setting.
        if (value.Length == 0)
            return true;

        switch (field)
        {
            case CEFormFieldResident:
                return uint.TryParse(value, out var id) &&
                       _records.TryGetRecord<GeneralStationRecord>(new StationRecordKey(id, station), out _);
            case CEFormFieldJob:
                return _proto.HasIndex<JobPrototype>(value);
            case CEFormFieldSum:
                return int.TryParse(value, out var sum) && sum >= 0 && sum <= CEFormFieldSum.MaxSum;
            default:
                return false;
        }
    }

    private void UpdateOpenUis()
    {
        var query = EntityQueryEnumerator<CEAccountingDeskComponent>();
        while (query.MoveNext(out var uid, out var desk))
        {
            if (_ui.IsUiOpen(uid, CEAccountingDeskUiKey.Key))
                UpdateUi((uid, desk));
        }
    }

    private void UpdateUi(Entity<CEAccountingDeskComponent> ent)
    {
        if (!_ui.IsUiOpen(ent.Owner, CEAccountingDeskUiKey.Key))
            return;

        var station = GetStation(ent);
        var residents = station is { } s ? _mail.GetRecipients(s) : new();
        var checklist = new List<CECertLine>();
        var certified = false;

        if (station is { } stationUid &&
            _form.GetDeskPaper(ent) is { } paper &&
            _formQuery.TryComp(paper, out var formComp) &&
            _proto.TryIndex(formComp.Form, out var form))
        {
            // The window has no per-viewer state: the check is made for whoever is using the desk first.
            uint sender = default;
            foreach (var actor in _ui.GetActors(ent.Owner, CEAccountingDeskUiKey.Key))
            {
                if (_mind.TryGetMind(actor, out var mindId, out _) && _manifest.TryGetCharacterRecord(mindId, out var key))
                    sender = key.Value.Id;

                break;
            }

            var signed = new HashSet<uint>();
            if (_signaturesQuery.TryComp(paper, out var signatures))
            {
                var netStation = GetNetEntity(stationUid);
                foreach (var signature in signatures.Signatures)
                {
                    if (signature.Station == netStation)
                        signed.Add(signature.RecordId);
                }
            }

            certified = _chancery.BuildChecklist(form, stationUid, sender, signed, formComp.Values, checklist);
        }

        _ui.SetUiState(ent.Owner, CEAccountingDeskUiKey.Key, new CEAccountingDeskUiState(residents, checklist, certified));
    }

    /// <summary>
    /// A desk away from the city grids belongs to the first station, like a mailbox.
    /// </summary>
    private EntityUid? GetStation(EntityUid desk)
    {
        return _mail.GetStation(desk);
    }
}
