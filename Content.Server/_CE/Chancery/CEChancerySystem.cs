using Content.Server._CE.CrewManifest;
using Content.Server._CE.Currency;
using Content.Server._CE.DayCycle;
using Content.Server._CE.Mail;
using Content.Server._CE.Salary;
using Content.Shared._CE.Chancery;
using Content.Shared._CE.DayCycle;
using Content.Shared._CE.Paper;
using Content.Shared.Roles;
using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Utility;

namespace Content.Server._CE.Chancery;

/// <summary>
/// The Imperial Chancery: handles the queue of sent papers at dawn, before the salaries accrue, and answers by letters.
/// </summary>
public sealed partial class CEChancerySystem : EntitySystem
{
    [Dependency] private CECrewManifestSystem _manifest = default!;
    [Dependency] private CECurrencySystem _currency = default!;
    [Dependency] private CEDayCounterSystem _dayCounter = default!;
    [Dependency] private CEMailSystem _mail = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private ISerializationManager _serialization = default!;
    [Dependency] private StationRecordsSystem _records = default!;

    [Dependency] private EntityQuery<CEPaperSignaturesComponent> _signaturesQuery = default!;

    private static readonly LocId NotByFormTitle = "ce-chancery-not-by-form-title";
    private static readonly LocId NotByFormText = "ce-chancery-not-by-form-text";
    private static readonly LocId NotEnoughSignatures = "ce-chancery-reason-signatures";
    private static readonly LocId UnknownForm = "ce-chancery-reason-unknown-form";
    private static readonly LocId ResidentDead = "ce-chancery-reason-resident-dead";
    private static readonly LocId NewsTitle = "ce-news-title";
    private static readonly LocId NewsLetter = "ce-news-letter";

    [SubscribeLocalEvent(before: [typeof(CESalarySystem)])]
    private void OnStartDay(CEGlobalStartDayEvent args)
    {
        var query = EntityQueryEnumerator<CEChanceryQueueComponent>();
        while (query.MoveNext(out var station, out var queue))
        {
            if (queue.Entries.Count == 0)
                continue;

            // Forms handled earlier change the city under the later ones, so each is checked in its turn.
            var entries = new List<CEChanceryEntry>(queue.Entries);
            queue.Entries.Clear();

            // One broken form must not take the others and the salaries of this dawn down with it.
            foreach (var entry in entries)
            {
                try
                {
                    Process(station, entry);
                }
                catch (Exception e)
                {
                    Log.Error($"Chancery failed to process a form from {entry.Sender} ({entry.Form}): {e}");
                }
            }
        }
    }

    private void Process(EntityUid station, CEChanceryEntry entry)
    {
        var requester = GetRequester(entry.Sender);
        var date = _dayCounter.GetDateText();

        if (entry.Form is not { } formId || !_proto.TryIndex(formId, out var form))
        {
            Send(entry.Sender,
                Loc.GetString(NotByFormTitle),
                Loc.GetString(NotByFormText, ("requester", requester), ("date", date)));
            return;
        }

        var args = GetFormArgs(form, entry.Values, station);
        args["requester"] = requester;
        args["form"] = Loc.GetString(form.Name);
        args["date"] = date;

        // A resident declared dead is out of every other form until they cancel it themselves.
        foreach (var field in form.Fields)
        {
            if (field is CEFormFieldResident &&
                entry.Values.TryGetValue(field.Key, out var rawResident) &&
                uint.TryParse(rawResident, out var residentId) &&
                _manifest.IsDeclaredDead(new StationRecordKey(residentId, station)))
            {
                Reject(form, entry, args, ResidentDead);
                return;
            }
        }

        var ctx = CreateContext(station, entry.Sender.Id, entry.Signed, entry.Values);
        if (!form.Certification.Check(ctx))
        {
            Reject(form, entry, args, NotEnoughSignatures);
            return;
        }

        var ev = _serialization.CreateCopy(form.Event, notNullableOverride: true);
        ev.Values = entry.Values;
        ev.Sender = entry.Sender;
        ev.Station = station;
        RaiseLocalEvent(station, (object) ev);

        if (ev.RejectReason is { } reason)
        {
            Reject(form, entry, args, reason);
            return;
        }

        var title = Loc.GetString(form.ApprovedTitle, ToArgs(args));
        var text = Loc.GetString(form.ApprovedText, ToArgs(args));
        Send(entry.Sender, title, text);
        foreach (var recipient in ev.Recipients)
        {
            if (!recipient.Equals(entry.Sender))
                Send(recipient, title, text);
        }

        SendNews(station, ev.News);

        // After the letters: the oldest thing in the mailbox is read first.
        foreach (var (recipient, parcel) in ev.Parcels)
        {
            if (!_mail.TrySendParcel(recipient, parcel))
                QueueDel(parcel);
        }
    }

    /// <summary>
    /// Every resident, but the declared dead, gets each piece of news as a letter.
    /// </summary>
    private void SendNews(EntityUid station, List<string> news)
    {
        if (news.Count == 0)
            return;

        var dead = _manifest.GetDeclaredDeadRecords();
        var title = Loc.GetString(NewsTitle);
        var date = _dayCounter.GetDateText();
        foreach (var recipient in _mail.GetRecipients(station))
        {
            var key = new StationRecordKey(recipient.RecordId, station);
            if (dead.Contains(key))
                continue;

            foreach (var body in news)
            {
                Send(key, title, Loc.GetString(NewsLetter, ("body", body), ("date", date)));
            }
        }
    }

    public CECertContext CreateContext(EntityUid station, uint? sender, HashSet<uint> signed, Dictionary<string, string> values)
    {
        return new CECertContext(_proto,
            station,
            sender,
            signed,
            values,
            id => _records.TryGetRecord<GeneralStationRecord>(new StationRecordKey(id, station), out var record)
                ? record.Name
                : Loc.GetString("ce-form-value-empty"),
            () => GetResidents(station));
    }

    /// <summary>
    /// Everyone in the records of the city with the job of the record.
    /// </summary>
    public List<CECertResident> GetResidents(EntityUid station)
    {
        var result = new List<CECertResident>();
        var dead = _manifest.GetDeclaredDeadRecords();
        foreach (var (id, record) in _records.GetRecordsOfType<GeneralStationRecord>(station))
        {
            result.Add(new CECertResident(id, record.JobPrototype, dead.Contains(new StationRecordKey(id, station))));
        }

        return result;
    }

    /// <summary>
    /// Record ids of those who signed the paper as residents of this station.
    /// </summary>
    public HashSet<uint> GetSignedIds(EntityUid paper, EntityUid station)
    {
        var signed = new HashSet<uint>();
        if (!_signaturesQuery.TryComp(paper, out var signatures))
            return signed;

        var netStation = GetNetEntity(station);
        foreach (var signature in signatures.Signatures)
        {
            if (signature.Station == netStation)
                signed.Add(signature.RecordId);
        }

        return signed;
    }

    /// <summary>
    /// What the form needs signed and what it has, as the checklist of the desk window.
    /// </summary>
    public CECertView BuildChecklist(CEFormPrototype form,
        EntityUid station,
        uint? sender,
        HashSet<uint> signed,
        Dictionary<string, string> values)
    {
        return form.Certification.Describe(CreateContext(station, sender, signed, values));
    }

    private void Reject(CEFormPrototype form, CEChanceryEntry entry, Dictionary<string, object> args, LocId reason)
    {
        args["reason"] = Loc.GetString(reason);
        Send(entry.Sender, Loc.GetString(form.RejectedTitle, ToArgs(args)), Loc.GetString(form.RejectedText, ToArgs(args)));
    }

    private void Send(StationRecordKey recipient, string title, string text)
    {
        _mail.TrySendLetter(recipient, text, title);
    }

    public static (string, object)[] ToArgs(Dictionary<string, object> args)
    {
        var result = new (string, object)[args.Count];
        var i = 0;
        foreach (var (key, value) in args)
        {
            result[i++] = (key, value);
        }

        return result;
    }

    /// <summary>
    /// The sender as the letters name them: job and full name, whatever the city knows.
    /// </summary>
    private string GetRequester(StationRecordKey key)
    {
        if (!_records.TryGetRecord<GeneralStationRecord>(key, out var record))
            return string.Empty;

        return string.IsNullOrEmpty(record.JobTitle) ? record.Name : $"{record.JobTitle} {record.Name}";
    }

    /// <summary>
    /// Values of the form as texts read them: residents by name, jobs by title, sums as coins.
    /// </summary>
    public Dictionary<string, object> GetFormArgs(CEFormPrototype form, Dictionary<string, string> values, EntityUid station)
    {
        var result = new Dictionary<string, object>();
        foreach (var field in form.Fields)
        {
            values.TryGetValue(field.Key, out var raw);
            result[field.Key] = FormatValue(field, raw, station);
        }

        return result;
    }

    /// <summary>
    /// A sum as coins in words, without markup. Nothing is a dash.
    /// </summary>
    private string PrettySum(int sum)
    {
        return sum <= 0 ? "—" : FormattedMessage.RemoveMarkupPermissive(_currency.GetCurrencyPrettyString(sum)).Trim();
    }

    /// <summary>
    /// One line per person: the name and the sum in coins.
    /// </summary>
    private string FormatSalaries(string raw, EntityUid station)
    {
        if (!CEFormFieldSalaries.TryParse(raw, out var salaries) || salaries.Count == 0)
            return Loc.GetString("ce-form-value-empty");

        var lines = new List<string>();
        foreach (var (id, sum) in salaries)
        {
            var name = _records.TryGetRecord<GeneralStationRecord>(new StationRecordKey(id, station), out var record)
                ? record.Name
                : Loc.GetString("ce-form-value-empty");
            var pretty = PrettySum(sum);
            lines.Add($"{name}: {pretty}");
        }

        return string.Join('\n', lines);
    }

    /// <summary>
    /// One line per department and for the governor: the name and the sum in coins.
    /// </summary>
    private string FormatFunding(string raw)
    {
        if (!CEFormFieldFunding.TryParse(raw, out var lines) || lines.Count == 0)
            return Loc.GetString("ce-form-value-empty");

        var result = new List<string>();
        foreach (var (line, sum) in lines)
        {
            string name;
            if (line == CEFormFieldFunding.GovernorLine)
                name = Loc.GetString("ce-form-funding-governor");
            else if (_proto.TryIndex<CEWorkDepartmentPrototype>(line, out var work))
                name = Loc.GetString(_proto.Index(work.Department).Name);
            else
                continue;

            result.Add($"{name}: {PrettySum(sum)}");
        }

        return string.Join('\n', result);
    }

    private string FormatValue(CEFormField field, string? raw, EntityUid station)
    {
        if (string.IsNullOrEmpty(raw))
            return Loc.GetString("ce-form-value-empty");

        switch (field)
        {
            case CEFormFieldResident:
                if (uint.TryParse(raw, out var id) &&
                    _records.TryGetRecord<GeneralStationRecord>(new StationRecordKey(id, station), out var record))
                    return record.Name;
                return Loc.GetString("ce-form-value-empty");
            case CEFormFieldJob:
                return _proto.TryIndex<JobPrototype>(raw, out var job)
                    ? Loc.GetString(job.Name)
                    : Loc.GetString("ce-form-value-empty");
            case CEFormFieldWorkDepartment:
                return _proto.TryIndex<CEWorkDepartmentPrototype>(raw, out var work)
                    ? Loc.GetString(_proto.Index(work.Department).Name)
                    : Loc.GetString("ce-form-value-empty");
            case CEFormFieldSalaries:
                return FormatSalaries(raw, station);
            case CEFormFieldFunding:
                return FormatFunding(raw);
            case CEFormFieldSum:
                return int.TryParse(raw, out var sum)
                    ? PrettySum(sum)
                    : Loc.GetString("ce-form-value-empty");
            default:
                return raw;
        }
    }
}
