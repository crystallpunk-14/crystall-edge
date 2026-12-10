using Content.Server._CE.CrewManifest;
using Content.Server._CE.Objectives.Systems;
using Content.Shared._CE.Coven;
using Content.Shared._CE.EntityEffect;
using Content.Shared._CE.Paper;
using Content.Shared._CE.Skill;
using Content.Shared.Actions;
using Content.Shared.Actions.Events;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mind;
using Content.Shared.Paper;
using Content.Shared.StationRecords;
using Robust.Server.Audio;
using Robust.Shared.Timing;

namespace Content.Server._CE.Coven;

/// <summary>
/// Writes soul contracts and closes the deals, see <see cref="CESoulContractActionComponent"/>.
/// </summary>
public sealed partial class CESoulContractSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private CECrewManifestSystem _manifest = default!;
    [Dependency] private CEObjectiveSoulDealsConditionSystem _deals = default!;
    [Dependency] private CEPatronGiftSystem _choice = default!;
    [Dependency] private CESharedSkillSystem _skill = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private PaperSystem _paper = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    [SubscribeLocalEvent]
    private void OnContractAction(CESoulContractActionEvent args)
    {
        if (args.Handled || !TryComp<CESoulContractActionComponent>(args.Action, out var comp))
            return;

        args.Handled = true;

        if (comp.ActiveContract is { } contract && !TerminatingOrDeleted(contract))
        {
            CloseDeal(args.Performer, (args.Action, comp), contract);
            return;
        }

        if (_timing.CurTime >= comp.NextContractTime)
            _choice.OpenChoice(args.Performer, args.Action, comp.Spells);
    }

    // Performing an action resets its cooldown after the handler, wiping the one set while closing a deal.
    [SubscribeLocalEvent]
    private void OnPerformed(Entity<CESoulContractActionComponent> ent, ref ActionPerformedEvent args)
    {
        if (ent.Comp.ActiveContract is null)
            ShowCooldown(ent);
    }

    [SubscribeLocalEvent]
    private void OnSpellChosen(Entity<CESoulContractActionComponent> ent, ref CESpellChosenEvent args)
    {
        var comp = ent.Comp;
        if (!comp.Spells.Contains(args.Spell) ||
            comp.ActiveContract is not null ||
            _timing.CurTime < comp.NextContractTime)
        {
            return;
        }

        var coordinates = Transform(args.User).Coordinates;
        var paper = SpawnAtPosition(comp.Contract, coordinates);
        var contract = EnsureComp<CESoulContractComponent>(paper);
        contract.Spell = args.Spell;
        contract.Action = ent;
        _paper.SetContent(paper, Loc.GetString(comp.Content, ("gift", _skill.GetSkillName(args.Spell))));
        _hands.PickupOrDrop(args.User, paper);

        comp.ActiveContract = paper;
        comp.NextContractTime = _timing.CurTime + comp.Cooldown;
        _metaData.SetEntityName(ent, Loc.GetString(comp.DealName));
        _metaData.SetEntityDescription(ent, Loc.GetString(comp.DealDescription));
        _actions.SetIcon(ent.Owner, comp.DealIcon);

        _audio.PlayPvs(comp.CreateSound, args.User);
        if (comp.CreateVfx is { } vfx)
            SpawnAtPosition(vfx, coordinates);
    }

    // The contract may be destroyed by anyone, not only burned by the deal.
    [SubscribeLocalEvent]
    private void OnContractShutdown(Entity<CESoulContractComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Action is not { } action ||
            TerminatingOrDeleted(action) ||
            !TryComp<CESoulContractActionComponent>(action, out var comp) ||
            comp.ActiveContract != ent.Owner)
        {
            return;
        }

        ResetAction((action, comp));
    }

    private void CloseDeal(EntityUid trader, Entity<CESoulContractActionComponent> action, EntityUid paper)
    {
        var position = _transform.GetMapCoordinates(paper);
        if (action.Comp.BurnVfx is { } vfx)
            Spawn(vfx, position);
        _audio.PlayPvs(action.Comp.BurnSound, _transform.ToCoordinates(position));

        if (TryComp<CESoulContractComponent>(paper, out var contract) && contract.Spell is { } spell)
        {
            foreach (var signer in GetSigners(paper))
            {

                var args = new CEEntityEffectArgs(EntityManager,
                    trader,
                    paper,
                    Angle.Zero,
                    0f,
                    signer,
                    Transform(signer).Coordinates);

                if (!Passes(action.Comp, args))
                    continue;

                foreach (var effect in action.Comp.Effects)
                {
                    effect.Effect(args);
                }

                _skill.TryAddSkill(signer, spell);
                _deals.AddDeal(trader);
                break;
            }
        }

        ResetAction(action);
        QueueDel(paper);
    }

    /// <summary>
    /// Bodies of the residents who signed the paper, in signing order.
    /// </summary>
    private List<EntityUid> GetSigners(EntityUid paper)
    {
        var signers = new List<EntityUid>();
        if (!TryComp<CEPaperSignaturesComponent>(paper, out var signatures))
            return signers;

        foreach (var signature in signatures.Signatures)
        {
            var key = new StationRecordKey(signature.RecordId, GetEntity(signature.Station));
            if (_manifest.TryGetMindByRecord(key, out var mindId) &&
                TryComp<MindComponent>(mindId, out var mind) &&
                mind.OwnedEntity is { } body &&
                !TerminatingOrDeleted(body))
            {
                signers.Add(body);
            }
        }

        return signers;
    }

    private static bool Passes(CESoulContractActionComponent comp, CEEntityEffectArgs args)
    {
        foreach (var condition in comp.Conditions)
        {
            if (!condition.Passes(args))
                return false;
        }

        return true;
    }

    private void ResetAction(Entity<CESoulContractActionComponent> action)
    {
        action.Comp.ActiveContract = null;

        if (MetaData(action).EntityPrototype is { } prototype)
        {
            _metaData.SetEntityName(action, prototype.Name);
            _metaData.SetEntityDescription(action, prototype.Description);
        }

        _actions.SetIcon(action.Owner, action.Comp.Icon);
        ShowCooldown(action);
    }

    private void ShowCooldown(Entity<CESoulContractActionComponent> action)
    {
        if (action.Comp.NextContractTime <= _timing.CurTime)
            return;

        _actions.SetCooldown(action.Owner,
            action.Comp.NextContractTime - action.Comp.Cooldown,
            action.Comp.NextContractTime);
    }
}
