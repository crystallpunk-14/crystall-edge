using Content.Shared._CE.Murk.Components;
using Content.Shared.Alert;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Rejuvenate;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Timing;

namespace Content.Shared._CE.Murk;

public abstract partial class CESharedMurkSystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;
    [Dependency] protected MobStateSystem _mobState = default!;

    [SubscribeLocalEvent]
    private void OnDissolvingRejuvenate(Entity<CEMurkDissolvingComponent> ent, ref RejuvenateEvent args)
    {
        if (ent.Comp.Converted || !TryComp<CEMurkDissolvingStatusComponent>(ent.Owner, out var status))
            return;

        SetDissolved(ent.Owner, status, 0f);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        UpdateDissolving();
    }

    private void UpdateDissolving()
    {
        var now = _timing.CurTime;

        var query = EntityQueryEnumerator<CEMurkDissolvingComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var dissolving, out var xform))
        {
            if (!dissolving.Enabled || dissolving.Converted)
                continue;

            if (now < dissolving.NextUpdate)
                continue;

            dissolving.NextUpdate = now + dissolving.Frequency;
            DirtyField(uid, dissolving, nameof(CEMurkDissolvingComponent.NextUpdate));

            // Beyond the world boundary nothing saves you - full speed, no modifiers.
            var outside = OutsideBoundary(uid, xform);
            var speed = outside
                ? dissolving.OutsideBoundarySpeed
                : InMurk(uid, xform)
                    ? dissolving.DissolvingSpeed
                    : -dissolving.RestoringSpeed;

            // The critical and the dead don't recover on their own.
            if (speed < 0f && _mobState.IsIncapacitated(uid))
                continue;

            AddDissolved((uid, dissolving), speed * (float)dissolving.Frequency.TotalSeconds, !outside);
        }
    }

    /// <summary>
    /// Shifts the dissolution level of an entity by <paramref name="delta"/> (negative restores it).
    /// </summary>
    public void AddDissolved(Entity<CEMurkDissolvingComponent?> ent, float delta, bool applyModifiers = true, float maxLevel = 1f)
    {
        if (!Resolve(ent, ref ent.Comp, false) || ent.Comp.Converted)
            return;

        if (applyModifiers)
            delta *= delta >= 0f ? GetDissolvingModifier(ent) : GetRestoringModifier(ent);

        var status = EnsureComp<CEMurkDissolvingStatusComponent>(ent);
        var max = Math.Clamp(MathF.Max(status.Dissolved, maxLevel), 0f, 1f);
        SetDissolved(ent, status, Math.Clamp(status.Dissolved + delta, 0f, max));
    }

    /// <summary>
    /// Puts the dissolution level of an entity at exactly <paramref name="level"/>.
    /// </summary>
    public void SetDissolvedLevel(Entity<CEMurkDissolvingComponent?> ent, float level)
    {
        if (!Resolve(ent, ref ent.Comp, false) || ent.Comp.Converted)
            return;

        SetDissolved(ent, EnsureComp<CEMurkDissolvingStatusComponent>(ent), Math.Clamp(level, 0f, 1f));
    }

    private bool SetDissolved(EntityUid uid, CEMurkDissolvingStatusComponent status, float value)
    {
        if (value == status.Dissolved)
            return false;

        status.Dissolved = value;
        DirtyField(uid, status, nameof(CEMurkDissolvingStatusComponent.Dissolved));
        _movement.RefreshMovementSpeedModifiers(uid);
        UpdateDissolvingAlert(uid, status);

        if (value >= 1f)
        {
            var ev = new CEMurkDissolvedEvent();
            RaiseLocalEvent(uid, ref ev);
        }

        return true;
    }
    public float GetDissolvingModifier(EntityUid uid)
    {
        if (!_statusEffects.TryEffectsWithComp<CEMurkDissolvingModifierComponent>(uid, out var effects))
            return 1f;

        var modifier = 1f;
        foreach (var effect in effects)
        {
            modifier *= effect.Comp1.DissolvingModifier;
        }

        return modifier;
    }

    private float GetRestoringModifier(EntityUid uid)
    {
        if (!_statusEffects.TryEffectsWithComp<CEMurkDissolvingModifierComponent>(uid, out var effects))
            return 1f;

        var modifier = 1f;
        foreach (var effect in effects)
        {
            modifier *= effect.Comp1.RestoringModifier;
        }

        return modifier;
    }

    private void UpdateDissolvingAlert(EntityUid uid, CEMurkDissolvingStatusComponent status)
    {
        if (status.Dissolved <= 0f)
        {
            _alerts.ClearAlert(uid, status.Alert);
            return;
        }

        short severity = status.Dissolved switch
        {
            <= 1f / 3f => 1,
            <= 2f / 3f => 2,
            _ => 3,
        };

        _alerts.ShowAlert(uid, status.Alert, severity);
    }
}

/// <summary>
/// Raised on an entity the moment the murk finishes dissolving it. The server turns it into a
/// murked soul from here.
/// </summary>
[ByRefEvent]
public record struct CEMurkDissolvedEvent;

/// <summary>
/// Broadcast once a dissolved body has fully turned into a murked soul and its player is gone.
/// </summary>
[ByRefEvent]
public record struct CEMurkSoulConvertedEvent(EntityUid Body);
