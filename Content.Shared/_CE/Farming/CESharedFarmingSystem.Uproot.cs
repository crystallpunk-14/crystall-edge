using System.Diagnostics.CodeAnalysis;
using Content.Shared._CE.Farming.Components;
using Content.Shared._CE.Farming.Planter;
using Content.Shared.DoAfter;
using Content.Shared.IdentityManagement;
using Content.Shared.Popups;
using Content.Shared.Verbs;

namespace Content.Shared._CE.Farming;

public abstract partial class CESharedFarmingSystem
{
    [Dependency] private SharedPopupSystem _uprootPopup = default!;

    /// <summary>
    /// The "pull out" verb, shown both on the plant itself and on the planter holding it.
    /// </summary>
    public bool TryGetUprootVerb(EntityUid plant, EntityUid user, [NotNullWhen(true)] out Verb? verb)
    {
        verb = null;

        if (!TryComp<CEPlantUprootComponent>(plant, out var uproot) || !uproot.Enabled)
            return false;

        verb = new Verb
        {
            Text = Loc.GetString("ce-farming-uproot-verb"),
            Act = () => StartUproot((plant, uproot), user),
        };
        return true;
    }

    [SubscribeLocalEvent]
    private void OnUprootVerbs(Entity<CEPlantUprootComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null)
            return;

        if (TryGetUprootVerb(ent, args.User, out var verb))
            args.Verbs.Add(verb);
    }

    private void StartUproot(Entity<CEPlantUprootComponent> ent, EntityUid user)
    {
        var target = CompOrNull<CEPlantPottedComponent>(ent)?.Planter ?? ent.Owner;

        var doAfterArgs = new DoAfterArgs(EntityManager,
            user,
            ent.Comp.Delay,
            new CEPlantUprootDoAfterEvent(),
            ent,
            target: target)
        {
            BreakOnDamage = true,
            BreakOnMove = true,
            NeedHand = true,
        };

        if (!_doAfter.TryStartDoAfter(doAfterArgs) || !_net.IsServer)
            return;

        _audio.PlayPvs(ent.Comp.Sound, Transform(target).Coordinates);

        if (target == ent.Owner || target == user)
            return;

        _uprootPopup.PopupEntity(
            Loc.GetString("ce-farming-uproot-on-you", ("user", Identity.Entity(user, EntityManager))),
            target,
            target,
            PopupType.LargeCaution);
    }

    [SubscribeLocalEvent]
    private void OnUprootDoAfter(Entity<CEPlantUprootComponent> ent, ref CEPlantUprootDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;

        if (_net.IsClient)
            return;

        if (PlantProducingQuery.TryComp(ent, out var producing))
            HarvestPlant((ent, producing), new HashSet<string>(producing.GatherKeys.Keys), null, out _);

        if (TryComp<CEPlantAdditionalProduceOnInteractComponent>(ent, out var whole) && PlantQuery.TryComp(ent, out var plant))
            HarvestWhole((ent, whole), plant);

        QueueDel(ent);
    }
}
