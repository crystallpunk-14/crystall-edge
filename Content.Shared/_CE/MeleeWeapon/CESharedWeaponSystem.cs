using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Robust.Shared.Analyzers;
using Content.Shared._CE.Animation.Core;
using Content.Shared._CE.Animation.Item.Components;
using Content.Shared._CE.EntityEffect;
using Content.Shared._CE.MeleeWeapon.Components;
using Content.Shared.ActionBlocker;
using Content.Shared.CombatMode;
using Content.Shared.Damage.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Item.ItemToggle.Components;
using Content.Shared.Stealth;
using Content.Shared.Stealth.Components;
using Content.Shared.Wieldable.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared._CE.MeleeWeapon;

public abstract partial class CESharedWeaponSystem : EntitySystem
{
    [Dependency] protected IGameTiming Timing = default!;
    [Dependency] protected ActionBlockerSystem Blocker = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] protected SharedCombatModeSystem CombatMode = default!;
    [Dependency] protected SharedInteractionSystem Interaction = default!;
    [Dependency] protected SharedTransformSystem TransformSystem = default!;
    [Dependency] private CESharedAnimationActionSystem _animationAction = default!;
    [Dependency] protected IPrototypeManager _proto = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private StealthSystem _stealth = default!;
    [Dependency] private SharedContainerSystem _container = default!;

    [Dependency] private EntityQuery<InStealthComponent> _stealthQuery = default!;

    [SubscribeLocalEvent]
    private void OnGetWeaponAnimation(Entity<CEWieldedWeaponComponent> ent, ref CEGetWeaponAnimationsEvent args)
    {
        if (args.Handled)
            return;

        if (!TryComp<WieldableComponent>(ent, out var wielded))
            return;

        if (!wielded.Wielded)
            return;

        if (!ent.Comp.Animations.TryGetValue(args.UseType, out var animations))
            return;

        args.Animations = animations;
        args.Handled = true;
    }

    /// <summary>
    /// Overrides attack animations while the weapon's <see cref="ItemToggleComponent"/> is activated.
    /// Deliberately ignores <see cref="CEGetWeaponAnimationsEvent.Handled"/> (and doesn't set it early-return
    /// friendly) so it always wins over <see cref="OnGetWeaponAnimation"/> regardless of subscription order.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnGetToggledWeaponAnimation(Entity<CEToggledWeaponAnimationComponent> ent, ref CEGetWeaponAnimationsEvent args)
    {
        if (!TryComp<ItemToggleComponent>(ent, out var toggle) || !toggle.Activated)
            return;

        if (!ent.Comp.Animations.TryGetValue(args.UseType, out var animations))
            return;

        args.Animations = animations;
        args.Handled = true;
    }

    [EventSubscription]
    private void OnClientAttackRequest(CEWeaponUseEvent ev, EntitySessionEventArgs args)
    {
        if (Timing.ApplyingState)
            return;

        if (args.SenderSession.AttachedEntity is not { } user)
            return;

        if (!TryGetWeapon(user, out var weapon) ||
            weapon.Value.Owner != GetEntity(ev.Weapon))
            return;

        EntityUid? cursorTarget = null;
        if (ev.CursorTarget is { } netTarget && TryGetEntity(netTarget, out var target))
            cursorTarget = target;

        TryUse(user, weapon.Value, ev.UseType, ev.Angle, cursorTarget);
    }

    [EventSubscription]
    private void OnClientStopRequest(CEStopWeaponUseEvent ev, EntitySessionEventArgs args)
    {
        var user = args.SenderSession.AttachedEntity;

        if (user == null)
            return;

        if (!TryGetWeapon(user.Value, out var weapon) ||
            weapon.Value.Owner != GetEntity(ev.Weapon))
            return;

        if (!weapon.Value.Comp.Using)
            return;

        weapon.Value.Comp.Using = false;
        DirtyField(weapon.Value.Owner, weapon.Value.Comp, nameof(CEWeaponComponent.Using));
    }

    [EventSubscription]
    private void OnArcHitEvent(CEWeaponArcHitEvent ev, EntitySessionEventArgs args)
    {
        if (Timing.ApplyingState)
            return;

        if (args.SenderSession.AttachedEntity is not { } user)
            return;

        var weaponEntity = GetEntity(ev.Weapon);
        if (!TryComp<CEWeaponComponent>(weaponEntity, out var weaponComp))
            return;

        // Validate the user holds this weapon in any hand (supports off-hand dual-wield attacks),
        // or that the weapon is the user's own body (unarmed attacks, e.g. fists/claws).
        var userHoldsWeapon = weaponEntity == user;
        if (!userHoldsWeapon)
        {
            foreach (var held in _hands.EnumerateHeld(user))
            {
                if (held == weaponEntity) { userHoldsWeapon = true; break; }
            }
        }
        if (!userHoldsWeapon) return;

        var weapon = new Entity<CEWeaponComponent>(weaponEntity, weaponComp);
        var targets = GetEntityList(ev.Targets);
        targets = ValidateArcTargets(user, weapon, targets, args.SenderSession);

        // Inline-effect attacks were already filtered by the arc itself, before the effects ran.
        if (ev.EffectSlot != null)
            FilterAttackTargets(user, weapon.Owner, targets);

        TryAttack(user, weapon, targets);
        ApplyArcEffects(user, weapon, targets, ev.EffectSlot, ev.Power);
        RaiseAfterAttack(user, weapon.Owner, targets);
    }

    /// <summary>
    /// Validates arc attack targets. Server overrides to check range and obstructions.
    /// </summary>
    protected virtual List<EntityUid> ValidateArcTargets(EntityUid user, Entity<CEWeaponComponent> weapon, List<EntityUid> targets, ICommonSession? session)
    {
        return targets;
    }

    /// <summary>
    /// Runs effects from the weapon's EffectSlot on validated targets.
    /// Server overrides to apply damage from the weapon's EffectSlot data.
    /// Client base does nothing — effects are applied in the Effect() loop during prediction.
    /// </summary>
    protected void ApplyArcEffects(EntityUid user, Entity<CEWeaponComponent> weapon, List<EntityUid> targets, string? effectSlot, float power = 1f)
    {
        if (effectSlot == null
            || !weapon.Comp.EffectSlots.TryGetValue(effectSlot, out var slotEffects)
            || targets.Count == 0)
            return;

        foreach (var target in targets)
        {
            var effectArgs = new CEEntityEffectArgs(
                EntityManager,
                user,
                weapon.Owner,
                Angle.Zero,
                1f,
                target,
                null,
                power,
                Melee: true);

            foreach (var slotEffect in slotEffects)
            {
                slotEffect.Effect(effectArgs);
            }
        }
    }

    /// <summary>
    /// Announces that a melee swing is over: its damage, if it hit anything, has already been dealt.
    /// </summary>
    protected void RaiseAfterAttack(EntityUid user, EntityUid weapon, List<EntityUid> targets)
    {
        var ev = new CEAfterAttackEvent(weapon, targets);
        RaiseLocalEvent(user, ev);
    }

    public bool TryUse(
        EntityUid user,
        Entity<CEWeaponComponent> used,
        CEUseType useType,
        Angle angle,
        EntityUid? cursorTarget = null)
    {
        var curTime = Timing.CurTime;

        if (!Blocker.CanAttack(user))
            return false;

        if (_animationAction.IsPlayingAnimation(user))
            return false;

        //Get animations
        List<CEAnimationEntry> animations = new();

        var animEv = new CEGetWeaponAnimationsEvent(used, useType, user);
        RaiseLocalEvent(used, animEv);

        if (animEv.Handled && animEv.Animations.Count != 0)
            animations = animEv.Animations;
        else //Get default animations
        {
            if (used.Comp.Animations.TryGetValue(useType, out var a))
                animations = a;
        }

        if (animations.Count == 0)
            return TryUseBodyFallback(user, used, useType, angle, cursorTarget);

        // Determine combo index.
        // Reset if: different use type, or combo deadline expired.
        var comboIndex = 0;
        if (used.Comp.LastComboUseType == useType && curTime < used.Comp.ComboResetDeadline)
            comboIndex = used.Comp.ComboIndex % animations.Count;

        var entry = animations[comboIndex];

        // Check all cost components (stamina, mana, charges, etc.)
        var attemptEv = new CEWeaponUseAttemptEvent(user, useType);
        RaiseLocalEvent(used, attemptEv);
        if (attemptEv.Cancelled)
            return false;

        var animationProtoId = entry.Anim;

        // Set before the animation starts, its arc effects read them.
        used.Comp.CursorTarget = cursorTarget;
        used.Comp.AttackAngle = angle;

        var animationSpeed = GetAnimationSpeed(user, used) * entry.Speed;
        if (!_animationAction.TryPlayAnimationToAngle(user, animationProtoId, angle, used.Owner, animationSpeed))
            return false;

        if (_stealthQuery.TryComp(user, out var userStealth))
            _stealth.ModifyVisibility(user, used.Comp.StealthRevealOnAttack, userStealth);

        // Consume resources after animation starts
        var usedEv = new CEWeaponUsedEvent(user, useType);
        RaiseLocalEvent(used, usedEv);

        // Calculate the deadline: animation duration * 1.5 (adjusted for playback speed).
        var animDuration = _proto.Index(animationProtoId).Duration;
        used.Comp.LastComboUseType = useType;
        used.Comp.ComboIndex = comboIndex + 1;
        used.Comp.ComboResetDeadline = curTime + (animDuration / animationSpeed) * 1.5;
        used.Comp.Using = true;
        Dirty(used);

        return true;
    }

    /// <summary>
    /// A held weapon without animations for this button falls back to the user's own body attack (e.g. a kick).
    /// </summary>
    private bool TryUseBodyFallback(
        EntityUid user,
        Entity<CEWeaponComponent> used,
        CEUseType useType,
        Angle angle,
        EntityUid? cursorTarget)
    {
        if (used.Owner == user || !TryComp<CEWeaponComponent>(user, out var body))
            return false;

        if (!TryUse(user, (user, body), useType, angle, cursorTarget))
            return false;

        // The client reads the held weapon's Using flag to gate held-button attacks.
        body.Using = false;
        Dirty(user, body);
        used.Comp.Using = true;
        Dirty(used);
        return true;
    }

    /// <summary>
    /// Whether a target at <paramref name="targetPos"/> lies inside an arc fanned around <paramref name="direction"/>.
    /// The target is a body, not a point, so the arc is widened by the angle half a tile subtends at its distance.
    /// </summary>
    public static bool IsInArc(Vector2 origin, Vector2 targetPos, Angle direction, float arcWidthDeg)
    {
        var delta = targetPos - origin;
        var distance = delta.Length();
        if (distance <= 0.5f)
            return true;

        var halfArc = arcWidthDeg * MathF.PI / 360f + MathF.Atan(0.5f / distance);
        var diff = Angle.ShortestDistance(new Angle(delta), direction);
        return Math.Abs(diff.Theta) <= halfArc;
    }

    /// <summary>
    /// The outermost container holding <paramref name="user"/> - the only thing it can hit from inside.
    /// </summary>
    public bool TryGetAttackerContainer(EntityUid user, out EntityUid container)
    {
        container = default;
        if (!_container.TryGetOuterContainer(user, Transform(user), out var outer))
            return false;

        container = outer.Owner;
        return true;
    }

    /// <summary>
    /// Removes targets that cancel <see cref="CEAttackAttemptEvent"/> (e.g. a raised parrying shield).
    /// Call exactly once per attack per peer, right before its effects run: handlers may have side effects.
    /// </summary>
    public void FilterAttackTargets(EntityUid user, EntityUid weapon, List<EntityUid> targets)
    {
        for (var i = targets.Count - 1; i >= 0; i--)
        {
            var ev = new CEAttackAttemptEvent(user, weapon);
            RaiseLocalEvent(targets[i], ev);

            if (ev.Cancelled)
                targets.RemoveAt(i);
        }
    }

    /// <summary>
    /// Per-target attack check: containers, pacifism, hidden subfloor entities etc.
    /// </summary>
    public bool CanAttackTarget(EntityUid user, EntityUid target)
    {
        return Blocker.CanAttack(user, target);
    }

    public bool TryGetWeapon(EntityUid entity, [NotNullWhen(true)] out Entity<CEWeaponComponent>? used)
    {
        used = null;

        var ev = new CEGetWeaponEvent();
        RaiseLocalEvent(entity, ev);
        if (ev.Handled && ev.Used != null)
        {
            used = ev.Used;
            return true;
        }

        // Use in-hands entity if available.
        if (_hands.TryGetActiveItem(entity, out var held))
        {
            if (TryComp<CEWeaponComponent>(held, out var heldWeapon))
            {
                used = (held.Value, heldWeapon);
                return true;
            }

            // Holding something that isn't a CE weapon (e.g. a gun) — don't fall back to
            // an unarmed attack, mirroring vanilla melee's behavior for a full hand.
            if (!HasComp<VirtualItemComponent>(held))
                return false;
        }

        // Use own body.
        if (TryComp<CEWeaponComponent>(entity, out var melee))
        {
            used = (entity, melee);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Returns the animation playback speed, where 1 = 100% speed, 2 = 200% speed
    /// </summary>
    private float GetAnimationSpeed(EntityUid entity, Entity<CEWeaponComponent> used)
    {
        var ev = new CEGetWeaponSpeedEvent();
        RaiseLocalEvent(entity, ev);
        RaiseLocalEvent(used, ev);

        var speed = ev.GetSpeed();
        return speed;
    }

    /// <summary>
    /// Called from <see cref="Content.Shared._CE.EntityEffect.Effects.WeaponArcAttack"/> when arc trace detects targets.
    /// Client overrides to send hit list to server. Server overrides to skip (waits for client event)
    /// unless the attacker is an NPC.
    /// </summary>
    public virtual void HandleArcAttackHit(EntityUid user, Entity<CEWeaponComponent> weapon, List<EntityUid> targets, string? effectSlot, float power = 1f)
    {
        TryAttack(user, weapon, targets);
    }

    public bool TryAttack(EntityUid user, Entity<CEWeaponComponent> weapon, List<EntityUid> targets)
    {
        // Only consider entities that can be attacked (have a damageable component).
        var valid = new List<EntityUid>();
        foreach (var target in targets)
        {
            if (!HasComp<DamageableComponent>(target))
                continue;

            valid.Add(target);
        }

        if (valid.Count == 0)
            return false;

        foreach (var target in valid)
        {
            var attackedEv = new CEAttackedEvent(user, weapon);
            RaiseLocalEvent(target, attackedEv);
        }

        _audio.PlayPredicted(weapon.Comp.HitSound, weapon, user);

        var usedEv = new CEAttackUsingEvent(user, valid);
        RaiseLocalEvent(weapon, usedEv);

        return true;
    }
}

/// <summary>
/// Raised on used weapon when attack hits something.
/// </summary>
public sealed partial class CEAttackUsingEvent(EntityUid user, List<EntityUid> targets) : EntityEventArgs
{
    public EntityUid User = user;
    public List<EntityUid> Targets = targets;
}

/// <summary>
/// Raised on a target before a CEWeaponComponent attack applies its effects to it. Cancel to make the attack miss it.
/// Raised once per attack on each peer, so handlers may cause side effects on the server.
/// </summary>
public sealed partial class CEAttackAttemptEvent(EntityUid attacker, EntityUid weapon) : CancellableEntityEventArgs
{
    public EntityUid Attacker = attacker;

    /// <summary>
    /// The attacking weapon. Equals <see cref="Attacker"/> for unarmed attacks.
    /// </summary>
    public EntityUid Weapon = weapon;
}

/// <summary>
/// Raised on attacked entity when it gets hit by a CEWeaponComponent attack.
/// </summary>
public sealed partial class CEAttackedEvent(EntityUid attacker, EntityUid weapon) : EntityEventArgs
{
    public EntityUid Attacker = attacker;
    public EntityUid Weapon = weapon;
}

/// <summary>
/// Raised on the attacker after every melee swing with a CEWeaponComponent, hit or miss, once its damage
/// has been dealt. <see cref="CEAfterAttackEvent.Targets"/> is empty on a miss. Relayed to status effects.
/// </summary>
public sealed partial class CEAfterAttackEvent(EntityUid weapon, List<EntityUid> targets) : EntityEventArgs
{
    public EntityUid Weapon = weapon;
    public List<EntityUid> Targets = targets;
}
