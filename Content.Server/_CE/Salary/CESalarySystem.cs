using Content.Server._CE.CrewManifest;
using Content.Server._CE.Currency;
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
    [Dependency] private CEMailSystem _mail = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedStorageSystem _storage = default!;
    [Dependency] private StationRecordsSystem _records = default!;

    [Dependency] private EntityQuery<CESalaryComponent> _salaryQuery = default!;

    private static readonly EntProtoId WalletPrototype = "CEWallet";

    /// <summary>
    /// One person of a working department: the head or the staff, whoever has a character the mail can reach.
    /// </summary>
    public readonly record struct Member(StationRecordKey Key, string Name, EntityUid Mind, bool IsHead);

    [SubscribeLocalEvent]
    private void OnRecordsStartup(Entity<StationRecordsComponent> ent, ref ComponentStartup args)
    {
        EnsureComp<CEBudgetComponent>(ent);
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
    /// What the department gets at the next dawn.
    /// </summary>
    public int GetBudget(EntityUid station, CEWorkDepartmentPrototype work)
    {
        return work.GetBudget(Math.Max(GetPeak(station), _player.PlayerCount));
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

        // The assigned salaries never go over the budget: the checks of the forms keep it so, this is the last safeguard.
        foreach (var member in members)
        {
            var assigned = Math.Min(GetAssigned(member.Mind, work), left);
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

            SendSalary(member.Key, total, assigned, memberShare, departmentName);
        }

        foreach (var member in members)
        {
            if (!member.IsHead)
                continue;

            _mail.TrySendLetter(member.Key,
                Loc.GetString("ce-salary-head-text",
                    ("department", departmentName),
                    ("budget", Pretty(GetBudget(station, work))),
                    ("share", Pretty(share)),
                    ("list", string.Join('\n', lines))),
                Loc.GetString("ce-salary-head-title", ("department", departmentName)));
        }
    }

    private void SendSalary(StationRecordKey recipient, int total, int assigned, int share, string department)
    {
        var coords = _mail.GetStorageCoordinates();
        var wallet = Spawn(WalletPrototype, coords);
        foreach (var coin in _currency.GenerateMoney(total, coords))
        {
            // A wallet that cannot hold the coins is a mistake of the prototype, the coin then goes by itself.
            if (!_storage.Insert(wallet, coin, out _, playSound: false))
                _mail.TrySendParcel(recipient, coin);
        }

        _mail.TrySendLetter(recipient,
            Loc.GetString("ce-salary-letter-text",
                ("department", department),
                ("amount", Pretty(total)),
                ("assigned", Pretty(assigned)),
                ("share", Pretty(share))),
            Loc.GetString("ce-salary-letter-title", ("department", department)));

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
