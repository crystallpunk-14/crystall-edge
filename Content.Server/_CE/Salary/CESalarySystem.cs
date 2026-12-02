using Content.Server._CE.CrewManifest;
using Content.Server._CE.Currency;
using Content.Server._CE.DayCycle;
using Content.Server._CE.Jobs;
using Content.Server._CE.Mail;
using Content.Shared._CE.Chancery;
using Content.Shared._CE.DayCycle;
using Content.Shared._CE.Salary;
using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Components;
using Content.Shared.StationRecords.Systems;
using Content.Shared.Storage.EntitySystems;
using Robust.Server.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._CE.Salary;

/// <summary>
/// The budgets of the working departments and the salaries paid out of them. Every dawn, after the chancery has handled
/// its queue, each person of a department gets their assigned salary and an equal share of what is left of the budget.
/// The money comes by mail, in a wallet.
/// </summary>
public sealed partial class CESalarySystem : EntitySystem
{
    [Dependency] private CECrewManifestSystem _manifest = default!;
    [Dependency] private CECurrencySystem _currency = default!;
    [Dependency] private CEDayCounterSystem _dayCounter = default!;
    [Dependency] private CEMailSystem _mail = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedStorageSystem _storage = default!;
    [Dependency] private StationRecordsSystem _records = default!;

    [Dependency] private EntityQuery<CESalaryComponent> _salaryQuery = default!;
    [Dependency] private EntityQuery<CECityFundingComponent> _fundingQuery = default!;

    private static readonly EntProtoId WalletPrototype = "CEWallet";

    /// <summary>
    /// One person of a working department: the head or the staff, whoever has a character the mail can reach.
    /// </summary>
    public readonly record struct Member(StationRecordKey Key, string Name, EntityUid Mind, bool IsHead);

    [SubscribeLocalEvent]
    private void OnRecordsStartup(Entity<StationRecordsComponent> ent, ref ComponentStartup args)
    {
        EnsureComp<CEBudgetComponent>(ent);
        EnsureComp<CECityFundingComponent>(ent);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var online = _player.PlayerCount;
        var query = EntityQueryEnumerator<CEBudgetComponent>();
        while (query.MoveNext(out _, out var budget))
        {
            if (online > budget.PeakOnline)
                budget.PeakOnline = online;
        }
    }

    // A salary belongs to a job of a department: any other job clears it.
    [SubscribeLocalEvent]
    private void OnJobChanged(ref CEJobChangedEvent args)
    {
        // The income of the governor is theirs alone: it ends with the post, the shares of the departments stay.
        if (args.OldJob == CEGovernor.Job)
        {
            var funding = EntityQueryEnumerator<CECityFundingComponent>();
            while (funding.MoveNext(out _, out var comp))
            {
                comp.Governor = 0;
            }
        }

        if (CEWorkDepartmentPrototype.TryFindByJob(_proto, args.NewJob, out var work))
        {
            var salary = EnsureComp<CESalaryComponent>(args.Mind);
            salary.Department = work.ID;
            salary.Amount = 0;
        }
        else
        {
            RemComp<CESalaryComponent>(args.Mind);
        }
    }

    [SubscribeLocalEvent]
    private void OnStartDay(CEGlobalStartDayEvent args)
    {
        var query = EntityQueryEnumerator<CEBudgetComponent, StationRecordsComponent>();
        while (query.MoveNext(out var station, out _, out _))
        {
            foreach (var work in _proto.EnumeratePrototypes<CEWorkDepartmentPrototype>())
            {
                try
                {
                    Pay(station, work);
                }
                catch (Exception e)
                {
                    Log.Error($"Salary of {work.ID} failed: {e}");
                }
            }

            try
            {
                PayGovernor(station);
            }
            catch (Exception e)
            {
                Log.Error($"Income of the governor failed: {e}");
            }
        }
    }

    /// <summary>
    /// The most players that were online at once, whatever station asks.
    /// </summary>
    public int GetPeak(EntityUid station)
    {
        return TryComp<CEBudgetComponent>(station, out var budget) ? budget.PeakOnline : 0;
    }

    /// <summary>
    /// All the funding of the city at the next dawn: the budgets of every working department as they are by the peak online.
    /// </summary>
    public int GetTotal(EntityUid station)
    {
        var peak = Math.Max(GetPeak(station), _player.PlayerCount);
        var total = 0;
        foreach (var work in _proto.EnumeratePrototypes<CEWorkDepartmentPrototype>())
        {
            total += work.GetBudget(peak);
        }

        return total;
    }

    public bool HasGovernor(EntityUid station)
    {
        foreach (var (_, record) in _records.GetRecordsOfType<GeneralStationRecord>(station))
        {
            if (record.JobPrototype == CEGovernor.Job.Id)
                return true;
        }

        return false;
    }

    /// <summary>
    /// The sums the form of the funding named for the departments and the governor, nothing if there was no form.
    /// </summary>
    public Dictionary<string, int> GetFunding(EntityUid station)
    {
        var result = new Dictionary<string, int>();
        if (!_fundingQuery.TryComp(station, out var funding))
            return result;

        foreach (var work in _proto.EnumeratePrototypes<CEWorkDepartmentPrototype>())
        {
            result[work.ID] = funding.Departments.GetValueOrDefault(work.ID);
        }

        result[CEFormFieldFunding.GovernorLine] = funding.Governor;
        return result;
    }

    public void SetFunding(EntityUid station, Dictionary<string, int> lines)
    {
        var funding = EnsureComp<CECityFundingComponent>(station);
        funding.Departments.Clear();
        foreach (var work in _proto.EnumeratePrototypes<CEWorkDepartmentPrototype>())
        {
            funding.Departments[work.ID] = lines.GetValueOrDefault(work.ID);
        }

        funding.Governor = lines.GetValueOrDefault(CEFormFieldFunding.GovernorLine);
    }

    /// <summary>
    /// What the department gets at the next dawn: its own line of the funding form and an equal part of what no line took.
    /// </summary>
    public int GetBudget(EntityUid station, CEWorkDepartmentPrototype work)
    {
        return GetBudgets(station).GetValueOrDefault(work.ID);
    }

    /// <summary>
    /// What every working department gets at the next dawn, by the id of the department.
    /// </summary>
    public Dictionary<string, int> GetBudgets(EntityUid station)
    {
        var lines = GetFunding(station);
        var shared = lines.GetValueOrDefault(CEFormFieldFunding.GovernorLine);
        var count = 0;
        foreach (var work in _proto.EnumeratePrototypes<CEWorkDepartmentPrototype>())
        {
            count++;
            shared += lines.GetValueOrDefault(work.ID);
        }

        var part = count > 0 ? Math.Max(0, GetTotal(station) - shared) / count : 0;
        var result = new Dictionary<string, int>();
        foreach (var work in _proto.EnumeratePrototypes<CEWorkDepartmentPrototype>())
        {
            result[work.ID] = lines.GetValueOrDefault(work.ID) + part;
        }

        return result;
    }

    /// <summary>
    /// Everyone in the department, the head first.
    /// </summary>
    public List<Member> GetMembers(EntityUid station, CEWorkDepartmentPrototype work)
    {
        var result = new List<Member>();
        foreach (var (id, record) in _records.GetRecordsOfType<GeneralStationRecord>(station))
        {
            var isHead = record.JobPrototype == work.Head.Id;
            if (!isHead && !work.IsStaff(_proto, record.JobPrototype))
                continue;

            var key = new StationRecordKey(id, station);
            if (!_manifest.TryGetMindByRecord(key, out var mind) || !_mail.CanReach(key))
                continue;

            var member = new Member(key, record.Name, mind.Value, isHead);
            if (isHead)
                result.Insert(0, member);
            else
                result.Add(member);
        }

        return result;
    }

    /// <summary>
    /// The salary assigned to a person in this department, nothing if it was assigned in another one.
    /// </summary>
    public int GetAssigned(EntityUid mind, CEWorkDepartmentPrototype work)
    {
        return _salaryQuery.TryComp(mind, out var salary) && salary.Department == work.ID ? salary.Amount : 0;
    }

    public int GetAssignedTotal(EntityUid station, CEWorkDepartmentPrototype work)
    {
        var total = 0;
        foreach (var member in GetMembers(station, work))
        {
            total += GetAssigned(member.Mind, work);
        }

        return total;
    }

    public void SetAssigned(EntityUid mind, CEWorkDepartmentPrototype work, int amount)
    {
        var salary = EnsureComp<CESalaryComponent>(mind);
        salary.Department = work.ID;
        salary.Amount = amount;
    }

    /// <summary>
    /// What every member gets at the next dawn: the assigned salary and the equal share of the rest of the budget.
    /// </summary>
    public Dictionary<uint, (int Assigned, int Share)> CalculatePayments(EntityUid station,
        CEWorkDepartmentPrototype work,
        List<Member> members)
    {
        var budget = GetBudget(station, work);
        var left = budget;
        var result = new Dictionary<uint, (int, int)>();

        // A budget smaller than the assigned salaries shrinks all of them in proportion. The assignments stay as they are
        // and come back with the budget.
        var assignedTotal = 0;
        foreach (var member in members)
        {
            assignedTotal += GetAssigned(member.Mind, work);
        }

        foreach (var member in members)
        {
            var assigned = GetAssigned(member.Mind, work);
            if (assignedTotal > budget)
                assigned = (int) ((long) assigned * budget / assignedTotal);

            assigned = Math.Min(assigned, left);
            left -= assigned;
            result[member.Key.Id] = (assigned, 0);
        }

        var share = members.Count > 0 ? left / members.Count : 0;
        foreach (var member in members)
        {
            result[member.Key.Id] = (result[member.Key.Id].Item1, share);
        }

        return result;
    }

    private void Pay(EntityUid station, CEWorkDepartmentPrototype work)
    {
        var members = GetMembers(station, work);
        if (members.Count == 0)
            return;

        var payments = CalculatePayments(station, work, members);
        var departmentName = Loc.GetString(_proto.Index(work.Department).Name);
        var lines = new List<string>();
        var share = 0;

        foreach (var member in members)
        {
            var (assigned, memberShare) = payments[member.Key.Id];
            var total = assigned + memberShare;
            share = memberShare;
            lines.Add($"{member.Name}: {Pretty(total)}");

            if (total <= 0)
                continue;

            SendSalary(member.Key, member.Name, total, assigned, memberShare, departmentName);
        }

        foreach (var member in members)
        {
            if (!member.IsHead)
                continue;

            _mail.TrySendLetter(member.Key,
                Loc.GetString("ce-salary-head-text",
                    ("date", _dayCounter.GetDateText()),
                    ("department", departmentName),
                    ("budget", Pretty(GetBudget(station, work))),
                    ("share", Pretty(share)),
                    ("list", string.Join('\n', lines))),
                Loc.GetString("ce-salary-head-title", ("department", departmentName)));
        }
    }

    /// <summary>
    /// The personal income of the governor from the funding form, paid like a salary.
    /// </summary>
    private void PayGovernor(EntityUid station)
    {
        if (!_fundingQuery.TryComp(station, out var funding) || funding.Governor <= 0)
            return;

        foreach (var (id, record) in _records.GetRecordsOfType<GeneralStationRecord>(station))
        {
            if (record.JobPrototype != CEGovernor.Job.Id)
                continue;

            var key = new StationRecordKey(id, station);
            if (!_manifest.TryGetMindByRecord(key, out _) || !_mail.CanReach(key))
                continue;

            SendCoins(key,
                funding.Governor,
                Loc.GetString("ce-salary-governor-text",
                    ("date", _dayCounter.GetDateText()),
                    ("name", record.Name),
                    ("amount", Pretty(funding.Governor))),
                Loc.GetString("ce-salary-governor-title"));
            return;
        }
    }

    private void SendSalary(StationRecordKey recipient, string name, int total, int assigned, int share, string department)
    {
        SendCoins(recipient,
            total,
            Loc.GetString("ce-salary-letter-text",
                ("date", _dayCounter.GetDateText()),
                ("name", name),
                ("department", department),
                ("amount", Pretty(total)),
                ("assigned", Pretty(assigned)),
                ("share", Pretty(share))),
            Loc.GetString("ce-salary-letter-title", ("department", department)));
    }

    private void SendCoins(StationRecordKey recipient, int total, string text, string title)
    {
        var coords = _mail.GetStorageCoordinates();
        var wallet = Spawn(WalletPrototype, coords);
        foreach (var coin in _currency.GenerateMoney(total, coords))
        {
            // A wallet that cannot hold the coins is a mistake of the prototype, the coin then goes by itself.
            if (!_storage.Insert(wallet, coin, out _, playSound: false))
                _mail.TrySendParcel(recipient, coin);
        }

        _mail.TrySendLetter(recipient, text, title);

        if (!_mail.TrySendParcel(recipient, wallet))
            QueueDel(wallet);
    }

    /// <summary>
    /// A sum as coins in words, without markup. Nothing is a dash.
    /// </summary>
    public string Pretty(int sum)
    {
        if (sum <= 0)
            return "—";

        return FormattedMessage.RemoveMarkupPermissive(_currency.GetCurrencyPrettyString(sum)).Trim();
    }
}
