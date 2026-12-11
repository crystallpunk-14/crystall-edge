using System.Diagnostics.CodeAnalysis;
using Content.Server._CE.Objectives;
using Content.Server._CE.Objectives.Components;
using Content.Server._CE.Roles;
using Content.Server.GameTicking;
using Content.Shared._CE.Deduction;
using Content.Shared._CE.Objectives.Components;
using Content.Shared._CE.Roles;
using Content.Shared.Ghost.Components;
using Content.Shared.Mind;
using Content.Shared.Mobs.Systems;
using Content.Shared.Roles;
using Content.Shared.Roles.Jobs;
using Robust.Server.GameObjects;
using Robust.Server.Player;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Deduction;

/// <summary>
/// Handles deduction boards: what they show, who can mark them and how they are scored at round end.
/// </summary>
public sealed partial class CEDeductionBoardSystem : EntitySystem
{
    private const string BoundUserInterface = "CEDeductionBoardBoundUserInterface";

    private const int RightScore = 1;
    private const int WrongScore = -2;

    /// <summary>
    /// The objective needs one point per this many residents, rounded up.
    /// </summary>
    private const int ResidentsPerRequiredPoint = 3;

    [Dependency] private CEObjectiveSystem _objectives = default!;
    [Dependency] private CESecretRoleSelectionSystem _secretRoles = default!;
    [Dependency] private GameTicker _gameTicker = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedJobSystem _jobs = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private bool RoundOver => _gameTicker.RunLevel == GameRunLevel.PostRound;

    [SubscribeLocalEvent]
    private void OnOpenBoardAction(CEOpenDeductionBoardActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        PreparePersonalBoard(args.Performer);
        _ui.TryToggleUi(args.Performer, CEDeductionBoardUiKey.Key, args.Performer);
    }

    // An item opens predictively: the client's request arrives before the server has the viewer and is
    // dropped, so the content is also sent as soon as the server opens the UI.
    [SubscribeLocalEvent]
    private void OnOpened(Entity<CEDeductionBoardComponent> ent, ref BoundUIOpenedEvent args)
    {
        if (CEDeductionBoardUiKey.Key.Equals(args.UiKey))
            SendData(ent, args.Actor);
    }

    // A UI opened by the server may not exist on the client yet when it is opened, so the client asks too.
    [SubscribeLocalEvent]
    private void OnRequest(Entity<CEDeductionBoardComponent> ent, ref CEDeductionBoardRequestMessage args)
    {
        SendData(ent, args.Actor);
    }

    [SubscribeLocalEvent]
    private void OnMark(Entity<CEDeductionBoardComponent> ent, ref CEDeductionBoardMarkMessage args)
    {
        if (RoundOver || !TryGetMarks(ent, args.Actor, out var marks, out var self))
            return;

        // The personal board skips the usual interaction checks, so that ghosts can read their results.
        if (ent.Comp.Personal && (HasComp<GhostComponent>(args.Actor) || _mobState.IsIncapacitated(args.Actor)))
            return;

        if (!TryGetEntity(args.Resident, out var resident) ||
            resident == self ||
            !HasComp<MindComponent>(resident) ||
            !_secretRoles.TryGetSecretRoles(resident.Value, out _, out _) ||
            !_proto.TryIndex(args.Role, out var role) ||
            !role.ShowOnDeductionBoard)
            return;

        SetMark(marks, resident.Value, args.Role, args.Mark);
        SendToViewers(ent);
    }

    [SubscribeLocalEvent]
    private void OnRoleGranted(ref CESecretRoleGrantedEvent args)
    {
        var query = EntityQueryEnumerator<CEObjectiveDeductionConditionComponent>();
        while (query.MoveNext(out var uid, out var objective))
        {
            UpdateDescription((uid, objective));
        }

        SendToAllViewers();
    }

    [SubscribeLocalEvent]
    private void OnObjectiveInitialize(Entity<CEObjectiveDeductionConditionComponent> ent, ref CEInitializeObjectiveEvent args)
    {
        ent.Comp.Mind = args.Holder.Owner;
        UpdateDescription(ent);
    }

    /// <summary>
    /// The points needed grow with the number of residents, so the description follows them.
    /// </summary>
    private void UpdateDescription(Entity<CEObjectiveDeductionConditionComponent> ent)
    {
        if (ent.Comp.Mind is not { } mind)
            return;

        _metaData.SetEntityDescription(ent,
            Loc.GetString("ce-deduction-board-objective-description", ("score", GetRequiredScore(mind))));
    }

    [SubscribeLocalEvent]
    private void OnObjectiveProgress(Entity<CEObjectiveDeductionConditionComponent> ent, ref CEGetObjectiveProgressEvent args)
    {
        if (!RoundOver || ent.Comp.Mind is not { } mind || !TryComp<CEDeductionBoardComponent>(mind, out var board))
        {
            args.Progress = 0f;
            return;
        }

        var required = GetRequiredScore(mind);
        args.Progress = required > 0 && GetScore(board, mind) >= required ? 1f : 0f;
    }

    [SubscribeLocalEvent]
    private void OnRunLevelChanged(GameRunLevelChangedEvent args)
    {
        if (args.New != GameRunLevel.PostRound)
            return;

        var objectives = EntityQueryEnumerator<CEObjectiveDeductionConditionComponent>();
        while (objectives.MoveNext(out var uid, out _))
        {
            _objectives.RefreshObjectiveProgress(uid);
        }

        SendToAllViewers();
        ShowResults();
    }

    /// <summary>
    /// Opens the results for everyone who has used their own board, dead or alive.
    /// </summary>
    private void ShowResults()
    {
        // Collected first: preparing a body adds the very component being enumerated.
        var bodies = new List<EntityUid>();
        var query = EntityQueryEnumerator<CEDeductionBoardComponent, MindComponent>();
        while (query.MoveNext(out _, out _, out var mind))
        {
            if (mind.UserId is { } user &&
                _player.TryGetSessionById(user, out var session) &&
                session.AttachedEntity is { } body)
                bodies.Add(body);
        }

        foreach (var body in bodies)
        {
            PreparePersonalBoard(body);
            _ui.OpenUi(body, CEDeductionBoardUiKey.Key, body);
        }
    }

    private void PreparePersonalBoard(EntityUid body)
    {
        EnsureComp<CEDeductionBoardComponent>(body).Personal = true;
        _ui.SetUi(body,
            CEDeductionBoardUiKey.Key,
            new InterfaceData(BoundUserInterface, interactionRange: -1f, requireInputValidation: false));
    }

    /// <summary>
    /// Finds the marks <paramref name="actor"/> sees on a board.
    /// </summary>
    /// <param name="self">The viewer's own mind, left out of a personal board and its score.</param>
    private bool TryGetMarks(
        Entity<CEDeductionBoardComponent> board,
        EntityUid actor,
        [NotNullWhen(true)] out CEDeductionBoardComponent? marks,
        out EntityUid? self)
    {
        marks = null;
        self = null;

        if (!board.Comp.Personal)
        {
            marks = board.Comp;
            return true;
        }

        if (board.Owner != actor ||
            !TryComp<ActorComponent>(actor, out var actorComp) ||
            !_mind.TryGetMind(actorComp.PlayerSession, out var mindId, out _))
            return false;

        marks = EnsureComp<CEDeductionBoardComponent>(mindId);
        self = mindId;
        return true;
    }

    private static void SetMark(
        CEDeductionBoardComponent board,
        EntityUid resident,
        ProtoId<CESecretRolePrototype> role,
        bool? mark)
    {
        if (!board.Marks.TryGetValue(resident, out var row))
            board.Marks[resident] = row = new Dictionary<ProtoId<CESecretRolePrototype>, bool>();

        if (mark is not { } value)
        {
            row.Remove(role);
            return;
        }

        // A resident is guessed to be only one role at a time.
        if (value && TryGetGuess(row, out var previous))
            row.Remove(previous);

        row[role] = value;
    }

    private static bool TryGetGuess(
        Dictionary<ProtoId<CESecretRolePrototype>, bool> row,
        out ProtoId<CESecretRolePrototype> role)
    {
        foreach (var (candidate, mark) in row)
        {
            if (!mark)
                continue;

            role = candidate;
            return true;
        }

        role = default;
        return false;
    }

    /// <summary>
    /// Points earned by the guesses on a board.
    /// </summary>
    /// <param name="self">A mind whose own row does not count.</param>
    public int GetScore(CEDeductionBoardComponent board, EntityUid? self)
    {
        var score = 0;
        foreach (var resident in GetResidents())
        {
            if (resident.Mind == self ||
                !board.Marks.TryGetValue(resident.Mind, out var row) ||
                !TryGetGuess(row, out var guess))
                continue;

            score += resident.Role == guess || resident.OriginalRole == guess ? RightScore : WrongScore;
        }

        return score;
    }

    /// <summary>
    /// Points needed for the objective of <paramref name="self"/>.
    /// </summary>
    public int GetRequiredScore(EntityUid self)
    {
        var residents = 0;
        foreach (var resident in GetResidents())
        {
            if (resident.Mind != self)
                residents++;
        }

        return (residents + ResidentsPerRequiredPoint - 1) / ResidentsPerRequiredPoint;
    }

    /// <summary>
    /// Every mind holding a secret role, including those who died or left the round.
    /// </summary>
    private List<Resident> GetResidents()
    {
        var residents = new List<Resident>();
        var query = EntityQueryEnumerator<MindComponent>();
        while (query.MoveNext(out var uid, out var mind))
        {
            if (_secretRoles.TryGetSecretRoles(uid, out var role, out var originalRole))
                residents.Add(new Resident(uid, mind, role.Value, originalRole ?? role.Value));
        }

        return residents;
    }

    private void SendToAllViewers()
    {
        // Collected first: sending a personal board may add the very component being enumerated.
        var boards = new List<Entity<CEDeductionBoardComponent>>();
        var query = EntityQueryEnumerator<CEDeductionBoardComponent>();
        while (query.MoveNext(out var uid, out var board))
        {
            if (_ui.IsUiOpen(uid, CEDeductionBoardUiKey.Key))
                boards.Add((uid, board));
        }

        foreach (var board in boards)
        {
            SendToViewers(board);
        }
    }

    private void SendToViewers(Entity<CEDeductionBoardComponent> board)
    {
        foreach (var actor in _ui.GetActors(board.Owner, CEDeductionBoardUiKey.Key))
        {
            SendData(board, actor);
        }
    }

    private void SendData(Entity<CEDeductionBoardComponent> board, EntityUid actor)
    {
        if (!TryGetMarks(board, actor, out var marks, out var self))
            return;

        var rows = new List<CEDeductionRow>();
        foreach (var (uid, mind, role, originalRole) in GetResidents())
        {
            if (uid == self)
                continue;

            _jobs.MindTryGetJobId(uid, out var job);

            List<ProtoId<CESecretRolePrototype>>? truth = null;
            if (RoundOver)
                truth = originalRole == role ? [role] : [originalRole, role];

            rows.Add(new CEDeductionRow(
                GetNetEntity(uid),
                mind.CharacterName ?? Loc.GetString("generic-unknown-title"),
                job,
                marks.Marks.TryGetValue(uid, out var row) ? new(row) : new(),
                truth));
        }

        rows.Sort(CompareByJob);

        int? score = RoundOver ? GetScore(marks, self) : null;

        _ui.ServerSendUiMessage(board.Owner, CEDeductionBoardUiKey.Key, new CEDeductionBoardDataMessage(rows, score), actor);
    }

    /// <summary>
    /// Orders residents by department, the head of each one first, then by job and name.
    /// </summary>
    private int CompareByJob(CEDeductionRow a, CEDeductionRow b)
    {
        var (weightA, headA) = GetJobOrder(a.Job);
        var (weightB, headB) = GetJobOrder(b.Job);

        var result = weightB.CompareTo(weightA);
        if (result == 0)
            result = headB.CompareTo(headA);
        if (result == 0)
            result = string.CompareOrdinal(a.Job?.Id, b.Job?.Id);

        return result != 0 ? result : string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
    }

    /// <summary>
    /// The weight of the department a job is listed under, and whether the job leads it. A job found only
    /// in a non-primary department (the governor in command) is listed under that one.
    /// </summary>
    private (int Weight, bool Head) GetJobOrder(ProtoId<JobPrototype>? job)
    {
        if (job is not { } jobId || !_jobs.TryGetAllDepartments(jobId, out var departments))
            return (int.MinValue, false);

        DepartmentPrototype? primary = null;
        DepartmentPrototype? other = null;
        foreach (var department in departments)
        {
            if (department.Primary)
                primary = department;
            else
                other = department;
        }

        return ((primary ?? other!).Weight, primary != null && other != null);
    }

    private readonly record struct Resident(
        EntityUid Mind,
        MindComponent Comp,
        ProtoId<CESecretRolePrototype> Role,
        ProtoId<CESecretRolePrototype> OriginalRole);
}
