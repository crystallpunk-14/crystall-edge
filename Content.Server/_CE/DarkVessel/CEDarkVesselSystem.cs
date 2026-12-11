using Content.Server._CE.Roles;
using Content.Server.Administration.Logs;
using Content.Server.Ghost;
using Content.Server.Mind;
using Content.Shared._CE.Character;
using Content.Shared._CE.DarkVessel;
using Content.Shared._CE.EntityEffect.Conditions;
using Content.Shared._CE.Skill;
using Content.Shared._CE.Skill.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.DarkVessel;

/// <summary>
/// Handles <see cref="CEDarkVesselActionEvent"/>: after a do-after next to a dead creature, moves the
/// performer's mind into it and heals it, while the old body drops dead. The new body's previous
/// owner, if it had one, goes to limbo.
/// </summary>
public sealed partial class CEDarkVesselSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private CECharacterSystem _character = default!;
    [Dependency] private CERevivableConditionSystem _revivable = default!;
    [Dependency] private CESecretRoleSelectionSystem _secretRoles = default!;
    [Dependency] private CESharedSkillSystem _skill = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private GhostSystem _ghost = default!;
    [Dependency] private MindSystem _mind = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    [SubscribeLocalEvent]
    private void OnAction(CEDarkVesselActionEvent args)
    {
        if (args.Handled || !TryComp<CEDarkVesselActionComponent>(args.Action, out var vessel))
            return;

        if (GetInvalidReason(args.Target) is { } reason)
        {
            _popup.PopupEntity(Loc.GetString(reason), args.Performer, args.Performer);
            return;
        }

        // Never marked as handled, so an interrupted attempt costs nothing: the cooldown is the one the
        // new body's action starts with.
        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager,
            args.Performer,
            vessel.Delay,
            new CEDarkVesselDoAfterEvent { Action = args.Action },
            null,
            args.Target)
        {
            Broadcast = true,
            BlockDuplicate = true,
            BreakOnMove = true,
            BreakOnDamage = true,
            RequireCanInteract = false,
        });
    }

    [SubscribeLocalEvent]
    private void OnDoAfter(CEDarkVesselDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target)
            return;

        var user = args.User;
        if (GetInvalidReason(target) is not null ||
            !TryComp<CEDarkVesselActionComponent>(args.Action, out var vessel) ||
            !_mind.TryGetMind(user, out var mindId, out var mind))
        {
            return;
        }

        args.Handled = true;

        // Read now: moving the skills deletes the action along with the old body's copy of the skill.
        var transferred = new List<ProtoId<CESkillPrototype>>(vessel.TransferredSkills);

        var leftEv = new CEDarkVesselLeftBodyEvent(target);
        RaiseLocalEvent(user, ref leftEv);

        EvictOwner(target);
        _mind.TransferTo(mindId, target, mind: mind);
        _character.TransferBody(user, target);

        _damageable.ClearAllDamage(target);
        _mobState.ChangeMobState(target, MobState.Alive, origin: user);
        _mobState.ChangeMobState(user, MobState.Dead);

        // Not every creature is able to do anything with a do-after on its own.
        EnsureComp<DoAfterComponent>(target);

        foreach (var skill in transferred)
        {
            // The source badge is dropped on removal, so take it first.
            var descriptor = _skill.GetDescriptor(user, skill);
            if (_skill.TryRemoveSkill(user, skill))
                _skill.TryAddSkill(target, skill, force: true, descriptor: descriptor);
        }

        _secretRoles.TransferRoleBody(user, target);

        _adminLog.Add(LogType.AntagSelection,
            LogImpact.High,
            $"{ToPrettyString(mindId):player} left the body {ToPrettyString(user)} for the body {ToPrettyString(target)}");
    }

    // Re-checked when the do-after ends, as the body may have been revived or taken in the meantime.
    private LocId? GetInvalidReason(EntityUid target)
    {
        return _revivable.IsRevivable(target, requirePlayer: false) ? null : "ce-corpse-required";
    }

    /// <summary>
    /// Casts the body's previous owner out for good - there is no body left to return to.
    /// </summary>
    private void EvictOwner(EntityUid body)
    {
        if (!_mind.TryGetMind(body, out var mindId, out var mind) || mind.UserId is null)
            return;

        // A character leaves for limbo here. A mind that is only visiting a ghost still owns the body
        // until it's moved into that ghost for good.
        if (mind.VisitingEntity is null)
            _ghost.OnGhostAttempt(mindId, false, viaCommand: true, forced: true, mind: mind);

        if (mind.VisitingEntity is not { } ghost)
            return;

        _mind.TransferTo(mindId, ghost, mind: mind);
        _ghost.SetCanReturnToBody((ghost, null), false);
    }
}
