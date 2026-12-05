using Content.Server._CE.CrewManifest;
using Content.Server._CE.Mail;
using Content.Server._CE.Salary;
using Content.Shared._CE.Chancery;
using Content.Shared._CE.Paper;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Mind;
using Content.Shared.Paper;
using Content.Shared.Popups;
using Content.Shared.Roles;
using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Events;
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
    [Dependency] private CESalarySystem _salary = default!;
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
    private void OnRecordCreated(ref GeneralRecordCreatedEvent args)
    {
        UpdateOpenUis();
    }

    [SubscribeLocalEvent]
    private void OnRecordRemoved(ref RecordRemovedEvent args)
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

        // The funding starts from how it is shared now, so a form left as it is changes nothing.
        if (GetStation(ent) is { } station)
        {
            foreach (var field in form.Fields)
            {
                if (field is CEFormFieldFunding)
                    comp.Values[field.Key] = GetCurrentFunding(station);
            }
        }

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
            !_form.CanReset(paper))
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

        // The list of salaries starts from the ones the chosen department has now.
        if (field is CEFormFieldWorkDepartment)
        {
            foreach (var other in form.Fields)
            {
                if (other is CEFormFieldSalaries salaries && salaries.DepartmentField == args.Key)
                    comp.Values[other.Key] = GetCurrentSalaries(station, args.Value);
            }
        }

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
        if (!TryGetSender(user, out var sender))
        {
            _popup.PopupEntity(Loc.GetString("ce-chancery-no-record"), ent, user);
            return;
        }

        var entry = new CEChanceryEntry
        {
            Sender = sender,
            Form = formComp.Form,
            Values = new Dictionary<string, string>(formComp.Values),
        };

        entry.Signed = _chancery.GetSignedIds(paper, station);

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
        _paper.SetContent(paper, Loc.GetString(form.PaperText, CEChancerySystem.ToArgs(args)));
    }

    private string GetCurrentSalaries(EntityUid station, string department)
    {
        if (!_proto.TryIndex<CEWorkDepartmentPrototype>(department, out var work))
            return string.Empty;

        var current = new List<KeyValuePair<uint, int>>();
        foreach (var member in _salary.GetMembers(station, work))
        {
            current.Add(new KeyValuePair<uint, int>(member.Key.Id, _salary.GetAssigned(member.Mind, work)));
        }

        return CEFormFieldSalaries.Serialize(current);
    }

    private string GetCurrentFunding(EntityUid station)
    {
        var lines = _salary.GetFunding(station);

        // Nobody to pay: the governor has no line.
        if (!_salary.HasGovernor(station))
            lines.Remove(CEFormFieldFunding.GovernorLine);

        return CEFormFieldFunding.Serialize(lines);
    }

    private bool IsValid(CEFormField field, string value, EntityUid station)
    {
        // An empty value clears the setting.
        if (value.Length == 0)
            return true;

        switch (field)
        {
            case CEFormFieldResident residentField:
            {
                if (!uint.TryParse(value, out var id))
                    return false;

                var key = new StationRecordKey(id, station);
                return _records.TryGetRecord<GeneralStationRecord>(key, out var record) &&
                       residentField.IsAllowed(_proto, record.JobPrototype, _manifest.IsDeclaredDead(key));
            }
            case CEFormFieldJob jobField:
                return _proto.TryIndex<JobPrototype>(value, out var job) && jobField.IsAllowed(_proto, job);
            case CEFormFieldSum:
                return int.TryParse(value, out var sum) && sum >= 0 && sum <= CEFormFieldSum.MaxSum;
            case CEFormFieldWorkDepartment:
                return _proto.HasIndex<CEWorkDepartmentPrototype>(value);
            case CEFormFieldSalaries:
                return CEFormFieldSalaries.TryParse(value, out _);
            case CEFormFieldFunding:
                return CEFormFieldFunding.TryParse(value, out _);
            default:
                return false;
        }
    }

    // A pen signed the paper: if it lies in a desk, the desk window shows the new signature.
    [SubscribeLocalEvent]
    private void OnPaperSigned(Entity<CEAccountingDeskComponent> ent, ref CEPaperSignedEvent args)
    {
        UpdateUi(ent);
    }

    private bool TryGetSender(EntityUid user, out StationRecordKey key)
    {
        key = default;
        if (!_mind.TryGetMind(user, out var mindId, out _) || !_manifest.TryGetCharacterRecord(mindId, out var found))
            return false;

        key = found.Value;
        return true;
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
        CECertView? checklist = null;

        if (station is { } stationUid &&
            _form.GetDeskPaper(ent) is { } paper &&
            _formQuery.TryComp(paper, out var formComp) &&
            _proto.TryIndex(formComp.Form, out var form))
        {
            // The window has no per-viewer state: the check is made for whoever is using the desk first.
            uint? sender = null;
            foreach (var actor in _ui.GetActors(ent.Owner, CEAccountingDeskUiKey.Key))
            {
                if (TryGetSender(actor, out var key))
                    sender = key.Id;

                break;
            }

            var signed = _chancery.GetSignedIds(paper, stationUid);
            checklist = _chancery.BuildChecklist(form, stationUid, sender, signed, formComp.Values);
        }

        var staff = new Dictionary<string, List<uint>>();
        var budgets = new Dictionary<string, int>();
        var jobs = new Dictionary<uint, string>();
        var dead = new HashSet<uint>();
        if (station is { } cityStation)
        {
            foreach (var resident in _chancery.GetResidents(cityStation))
            {
                if (resident.Job != null)
                    jobs[resident.Id] = resident.Job;

                if (resident.Dead)
                    dead.Add(resident.Id);
            }

            budgets = _salary.GetBudgets(cityStation);
            foreach (var work in _proto.EnumeratePrototypes<CEWorkDepartmentPrototype>())
            {
                var ids = new List<uint>();
                foreach (var member in _salary.GetMembers(cityStation, work))
                {
                    ids.Add(member.Key.Id);
                }

                staff[work.ID] = ids;
            }
        }

        var funding = station is { } fundedStation ? _salary.GetTotal(fundedStation) : 0;
        var hasGovernor = station is { } governedStation && _salary.HasGovernor(governedStation);

        _ui.SetUiState(ent.Owner,
            CEAccountingDeskUiKey.Key,
            new CEAccountingDeskUiState(residents, jobs, dead, checklist, staff, budgets, funding, hasGovernor));
    }

    /// <summary>
    /// A desk away from the city grids belongs to the first station, like a mailbox.
    /// </summary>
    private EntityUid? GetStation(EntityUid desk)
    {
        return _mail.GetStation(desk);
    }
}
