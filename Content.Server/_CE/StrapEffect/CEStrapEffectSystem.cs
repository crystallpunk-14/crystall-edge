using Content.Server.Power.EntitySystems;
using Content.Shared._CE.EntityEffect;
using Content.Shared._CE.StrapEffect;
using Content.Shared.Buckle.Components;
using Content.Shared.DoAfter;
using Content.Shared.Power;
using Robust.Server.Audio;
using Robust.Server.GameObjects;
using Robust.Shared.Timing;

namespace Content.Server._CE.StrapEffect;

public sealed partial class CEStrapEffectSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private PointLightSystem _light = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<CEStrapEffectComponent, StrapComponent>();
        while (query.MoveNext(out var uid, out var effect, out var strap))
        {
            if (effect.ActiveDoAfter is not null)
            {
                UpdateCycle((uid, effect), strap);
                continue;
            }

            if (_timing.CurTime < effect.NextCycleTime)
                continue;

            if (!this.IsPowered(uid, EntityManager))
                continue;

            if (GetBuckled(strap) is not { } target || !CanAffect(uid, effect, target))
                continue;

            var doAfterArgs = new DoAfterArgs(EntityManager,
                uid,
                effect.Duration,
                new CEStrapEffectDoAfterEvent(),
                uid,
                target,
                uid)
            {
                BreakOnMove = false,
                BreakOnDamage = false,
                NeedHand = false,
                RequireCanInteract = false,
            };

            if (!_doAfter.TryStartDoAfter(doAfterArgs, out var doAfterId))
                continue;

            effect.ActiveDoAfter = doAfterId;
            effect.NextCycleTime = _timing.CurTime + effect.Duration + effect.Cooldown;
            effect.NextPulseTime = _timing.CurTime;
            effect.StartSoundStream = _audio.PlayPvs(effect.StartSound, uid)?.Entity;
            SetActive(uid, true);
        }
    }

    private void UpdateCycle(Entity<CEStrapEffectComponent> ent, StrapComponent strap)
    {
        if (GetBuckled(strap) is not { } target || !CanAffect(ent, ent.Comp, target))
        {
            BreakCycle(ent);
            return;
        }

        if (_timing.CurTime < ent.Comp.NextPulseTime)
            return;

        ent.Comp.NextPulseTime = _timing.CurTime + ent.Comp.PulseInterval;
        Apply(ent, target, ent.Comp.PulseEffects);
    }

    private EntityUid? GetBuckled(StrapComponent strap)
    {
        foreach (var buckled in strap.BuckledEntities)
        {
            return buckled;
        }

        return null;
    }

    private bool CanAffect(EntityUid uid, CEStrapEffectComponent comp, EntityUid target)
    {
        var args = GetArgs(uid, target);
        foreach (var condition in comp.Conditions)
        {
            if (!condition.Passes(args))
                return false;
        }

        return true;
    }

    private CEEntityEffectArgs GetArgs(EntityUid uid, EntityUid target)
    {
        return new CEEntityEffectArgs(EntityManager, uid, uid, Angle.Zero, 0f, target, Transform(target).Coordinates);
    }

    private void Apply(EntityUid uid, EntityUid target, List<CEEntityEffect> effects)
    {
        var args = GetArgs(uid, target);
        foreach (var effect in effects)
        {
            effect.Effect(args);
        }
    }

    [SubscribeLocalEvent]
    private void OnDoAfter(Entity<CEStrapEffectComponent> ent, ref CEStrapEffectDoAfterEvent args)
    {
        EndCycle(ent);

        if (args.Cancelled || args.Handled || args.Target is not { } target)
            return;

        if (!TryComp<BuckleComponent>(target, out var buckle) || buckle.BuckledTo != ent.Owner)
            return;

        args.Handled = true;

        var coords = Transform(target).Coordinates;
        Apply(ent, target, ent.Comp.Effects);

        _audio.PlayPvs(ent.Comp.FinishSound, ent);

        if (ent.Comp.Vfx is { } vfx)
            SpawnAtPosition(vfx, coords);
    }

    [SubscribeLocalEvent]
    private void OnUnstrapped(Entity<CEStrapEffectComponent> ent, ref UnstrappedEvent args)
    {
        BreakCycle(ent);
    }

    [SubscribeLocalEvent]
    private void OnPowerChanged(Entity<CEStrapEffectComponent> ent, ref PowerChangedEvent args)
    {
        if (!args.Powered)
            BreakCycle(ent);
    }

    private void BreakCycle(Entity<CEStrapEffectComponent> ent)
    {
        if (ent.Comp.ActiveDoAfter is not { } doAfter)
            return;

        ent.Comp.NextCycleTime = _timing.CurTime + ent.Comp.Cooldown;
        EndCycle(ent);
        _doAfter.Cancel(doAfter);
    }

    private void EndCycle(Entity<CEStrapEffectComponent> ent)
    {
        ent.Comp.ActiveDoAfter = null;
        ent.Comp.StartSoundStream = _audio.Stop(ent.Comp.StartSoundStream);
        SetActive(ent, false);
    }

    private void SetActive(EntityUid uid, bool active)
    {
        _appearance.SetData(uid, CEStrapEffectVisuals.Active, active);

        if (_light.TryGetLight(uid, out var light))
            _light.SetEnabled(uid, active, light);
    }
}
