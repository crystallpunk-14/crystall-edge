using Content.Shared._CE.Animation.Item.Components;
using Content.Shared._CE.MeleeWeapon.Components;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Robust.Shared.Analyzers;

namespace Content.Shared._CE.MeleeWeapon;

public abstract partial class CESharedWeaponSystem
{
    [Dependency] private SharedStaminaSystem _stamina = default!;

    [SubscribeLocalEvent]
    private void OnStaminaCostAttempt(Entity<CEWeaponStaminaCostComponent> ent, ref CEWeaponUseAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        if (!ent.Comp.Costs.TryGetValue(args.UseType, out var cost) || cost <= 0f)
            return;

        if (!TryComp<StaminaComponent>(args.User, out var stamina))
            return;

        // Spending the whole remainder would stamina-crit the user, so it is not allowed either.
        var totalCost = GetStaminaCost(args.User, ent, args.UseType);
        if (stamina.Critical || stamina.StaminaDamage + totalCost >= stamina.CritThreshold)
            args.Cancel();
    }

    /// <summary>
    /// Total stamina a single use of the weapon would spend, including everything used together with it.
    /// </summary>
    public float GetStaminaCost(EntityUid user, EntityUid weapon, CEUseType useType)
    {
        var ev = new CEGetWeaponStaminaCostEvent(user, useType);
        RaiseLocalEvent(weapon, ev);
        return ev.Cost;
    }

    [SubscribeLocalEvent]
    private void OnGetStaminaCost(Entity<CEWeaponStaminaCostComponent> ent, ref CEGetWeaponStaminaCostEvent args)
    {
        args.Cost += ent.Comp.Costs.GetValueOrDefault(args.UseType);
    }

    [SubscribeLocalEvent]
    private void OnStaminaCostUsed(Entity<CEWeaponStaminaCostComponent> ent, ref CEWeaponUsedEvent args)
    {
        if (!ent.Comp.Costs.TryGetValue(args.UseType, out var cost) || cost <= 0f)
            return;

        _stamina.TakeStaminaDamage(args.User, cost, visual: false, ignoreResist: true);
    }
}
