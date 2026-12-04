using Content.Server._CE.Confirm;
using Content.Shared._CE.Character;
using Content.Shared._CE.Limbo;
using Content.Shared.Ghost.Components;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Limbo;

// The dead: a character waits in their body and may give up waiting, anyone else becomes an observer at once.
public sealed partial class CELimboSystem
{
    [Dependency] private MobStateSystem _mobState = default!;

    private static readonly EntProtoId EnterLimboAction = "CEActionEnterLimbo";

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<CEPendingObserverComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            RemCompDeferred<CEPendingObserverComponent>(uid);

            if (_mobState.IsDead(uid) &&
                _mind.TryGetMind(uid, out var mindId, out var mind) &&
                mind.UserId != null &&
                !HasComp<CECharacterComponent>(mindId))
            {
                _ghost.OnGhostAttempt(mindId, false, mind: mind);
            }
        }
    }

    [SubscribeLocalEvent]
    private void OnMobStateChanged(MobStateChangedEvent args)
    {
        RefreshDeadBody(args.Target);
    }

    [SubscribeLocalEvent]
    private void OnMindAdded(Entity<MindContainerComponent> ent, ref MindAddedMessage args)
    {
        RefreshDeadBody(ent);
    }

    [SubscribeLocalEvent]
    private void OnMindRemoved(Entity<CEDeadInBodyComponent> ent, ref MindRemovedMessage args)
    {
        if (!TerminatingOrDeleted(ent))
            RemoveEnterLimboAction(ent);
    }

    private void RefreshDeadBody(EntityUid body)
    {
        if (TerminatingOrDeleted(body))
            return;

        if (!_mobState.IsDead(body) ||
            HasComp<GhostComponent>(body) ||
            !_mind.TryGetMind(body, out var mindId, out var mind) ||
            mind.UserId == null)
        {
            if (TryComp<CEDeadInBodyComponent>(body, out var gone))
                RemoveEnterLimboAction((body, gone));

            return;
        }

        // Not right away: whoever else reacts to the death still has to find the mind in the body.
        if (!HasComp<CECharacterComponent>(mindId))
        {
            EnsureComp<CEPendingObserverComponent>(body);
            return;
        }

        var dead = EnsureComp<CEDeadInBodyComponent>(body);
        _actions.AddAction(body, ref dead.Action, EnterLimboAction);
    }

    private void RemoveEnterLimboAction(Entity<CEDeadInBodyComponent> ent)
    {
        if (ent.Comp.Action is not { } action)
            return;

        _actions.RemoveAction(ent.Owner, action);
        QueueDel(action);
        ent.Comp.Action = null;
    }

    [SubscribeLocalEvent]
    private void OnEnterLimboAction(CEEnterLimboActionEvent args)
    {
        if (args.Handled || !TryComp<ActorComponent>(args.Performer, out var actor))
            return;

        args.Handled = true;

        var body = args.Performer;
        var session = actor.PlayerSession;
        _eui.OpenEui(
            new CEConfirmEui("ce-limbo-confirm-death-title",
                "ce-limbo-confirm-death-text",
                () => GiveUpBody(body, session)),
            session);
    }

    private void GiveUpBody(EntityUid body, ICommonSession session)
    {
        // The window may be answered long after it was opened: the body could have been revived since.
        if (TerminatingOrDeleted(body) ||
            session.AttachedEntity != body ||
            !_mobState.IsDead(body) ||
            !_mind.TryGetMind(body, out var mindId, out var mind))
        {
            return;
        }

        _ghost.OnGhostAttempt(mindId, false, mind: mind);
    }
}
