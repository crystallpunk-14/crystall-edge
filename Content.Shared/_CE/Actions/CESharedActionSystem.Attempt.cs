using Content.Shared._CE.Actions.Components;
using Content.Shared._CE.Animation.Item.Components;
using Content.Shared._CE.EntityEffect;
using Content.Shared.Actions.Components;
using Content.Shared.Actions.Events;
using Content.Shared.Damage.Components;
using Content.Shared.Examine;
using Content.Shared.Mind.Components;
using Content.Shared.Power.Components;
using Content.Shared.SSDIndicator;
using Robust.Shared.Analyzers;
using Robust.Shared.Map;

namespace Content.Shared._CE.Actions;

public abstract partial class CESharedActionSystem
{
    [Dependency] private ExamineSystemShared _examine = default!;

    /// <summary>
    /// Before using a spell, a mana check is made for the amount of mana to show warnings.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnManacostActionAttempt(Entity<CEActionManaCostComponent> ent, ref ActionAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        if (!TryComp<ActionComponent>(ent, out var action))
            return;

        //Total mana required
        var requiredMana = ent.Comp.ManaCost;

        if (ent.Comp.CanModifyManacost)
        {
            var manaEv = new CECalculateManacostEvent(args.User, ent.Comp.ManaCost);

            RaiseLocalEvent(args.User, manaEv);

            if (action.Container is not null)
                RaiseLocalEvent(action.Container.Value, manaEv);

            requiredMana = manaEv.TotalManacost;
        }

        //Trying get mana from performer
        if (!TryComp<BatteryComponent>(args.User, out var playerMana))
        {
            Popup.PopupEntity(Loc.GetString("ce-magic-spell-no-mana-component"), args.User, args.User);
            args.Cancelled = true;
            return;
        }

        if (_battery.GetCharge((args.User, playerMana)) < requiredMana)
        {
            Popup.PopupEntity(Loc.GetString("ce-magic-spell-not-enough-mana"), args.User, args.User);
            args.Cancelled = true;
        }
    }

    [SubscribeLocalEvent]
    private void OnWeaponRequiredActionAttempt(Entity<CEActionWeaponRequiredComponent> ent, ref ActionAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        if (_hand.TryGetActiveItem(args.User, out var held) &&
            HasComp<CEWeaponComponent>(held))
            return;

        Popup.PopupEntity(Loc.GetString("ce-magic-weapon-required"), args.User, args.User);
        args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnActionSSDAttempt(Entity<CEActionSSDBlockComponent> ent, ref ActionValidateEvent args)
    {
        if (args.Invalid)
            return;

        if (!TryComp<SSDIndicatorComponent>(GetEntity(args.Input.EntityTarget), out var ssdIndication))
            return;

        if (ssdIndication.IsSSD)
        {
            Popup.PopupEntity(Loc.GetString("ce-magic-spell-ssd"), args.User, args.User);
            args.Invalid = true;
        }
    }

    [SubscribeLocalEvent]
    private void OnTargetConditionsValidate(Entity<CEActionTargetConditionsComponent> ent, ref ActionValidateEvent args)
    {
        if (args.Invalid)
            return;

        var target = GetEntity(args.Input.EntityTarget) is { Valid: true } entityTarget ? entityTarget : (EntityUid?) null;
        var position = GetCoordinates(args.Input.EntityCoordinatesTarget);
        if (target is null && position is null)
            return;

        var effectArgs = new CEEntityEffectArgs(EntityManager, args.User, null, Angle.Zero, 1f, target, position);
        foreach (var condition in ent.Comp.Conditions)
        {
            if (condition.Passes(effectArgs))
                continue;

            var description = condition.GetDescription(EntityManager, _proto);
            if (description != string.Empty)
                Popup.PopupEntity(description, args.User, args.User);

            args.Invalid = true;
            return;
        }
    }

    [SubscribeLocalEvent]
    private void OnTargetRequireMindValidate(Entity<CEActionTargetRequireMindComponent> ent, ref ActionValidateEvent args)
    {
        if (args.Invalid)
            return;

        if (GetEntity(args.Input.EntityTarget) is not { Valid: true } target)
            return;

        if (TryComp<MindContainerComponent>(target, out var mindContainer) && mindContainer.HasMind)
            return;

        Popup.PopupEntity(Loc.GetString("ce-magic-spell-target-no-mind"), args.User, args.User);
        args.Invalid = true;
    }

    [SubscribeLocalEvent]
    private void OnLineOfSightValidate(Entity<CEActionRequireLineOfSightComponent> ent, ref ActionValidateEvent args)
    {
        if (args.Invalid)
            return;

        EntityCoordinates? target = null;
        if (args.Input.EntityCoordinatesTarget is { } netCoords)
            target = GetCoordinates(netCoords);
        else if (GetEntity(args.Input.EntityTarget) is { Valid: true } targetEntity)
            target = Transform(targetEntity).Coordinates;

        if (target is not { } coords)
            return;

        var range = TryComp<TargetActionComponent>(ent, out var targetAction) ? targetAction.Range : 0f;

        // Raycasts the occluder tree (the same OccluderComponent data that drives client FOV/lighting),
        // not physics fixtures — so opaque walls block the action while transparent windows do not.
        if (_examine.InRangeUnOccluded(args.User, coords, range))
            return;

        Popup.PopupEntity(Loc.GetString("dash-ability-cant-see"), args.User, args.User);
        args.Invalid = true;
    }

    [SubscribeLocalEvent]
    private void OnStaminaCostActionAttempt(Entity<CEActionStaminaCostComponent> ent, ref ActionAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        if (!TryComp<StaminaComponent>(args.User, out var staminaComp))
            return;

        // Spending the whole remainder would stamina-crit the user, so it is not allowed either.
        if (staminaComp.StaminaDamage + ent.Comp.Cost >= staminaComp.CritThreshold)
            args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnRequireNightActionAttempt(Entity<CEActionRequireNightComponent> ent, ref ActionAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        if (_transform.GetMap(args.User) is { } map && !_dayCycle.IsDayNow(map))
            return;

        Popup.PopupEntity(Loc.GetString("ce-action-require-night"), args.User, args.User);
        args.Cancelled = true;
    }
}
