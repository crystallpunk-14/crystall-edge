using Content.Server.Fluids.EntitySystems;
using Content.Server.Power.EntitySystems;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Examine;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Timing;

namespace Content.Server._CE.ReagentSprayer;

public sealed partial class CEReagentSprayerSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;
    [Dependency] private SmokeSystem _smoke = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<CEReagentSprayerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var sprayer, out var xform))
        {
            // The cooldown only starts on a spray, so restoring power fires the machine at once
            if (_timing.CurTime < sprayer.NextSprayTime)
                continue;

            if (!xform.Anchored || !this.IsPowered(uid, EntityManager))
                continue;

            Spray((uid, sprayer), xform);
        }
    }

    private void Spray(Entity<CEReagentSprayerComponent> ent, TransformComponent xform)
    {
        if (!_solutionContainer.TryGetSolution(ent.Owner, ent.Comp.Solution, out var tank, out var solution) || solution.Volume <= 0)
            return;

        ent.Comp.NextSprayTime = _timing.CurTime + ent.Comp.CloudDuration;

        var portion = _solutionContainer.SplitSolution(tank.Value, ent.Comp.Portion);
        var smoke = SpawnAtPosition(ent.Comp.SmokeProto, xform.Coordinates);

        _smoke.StartSmoke(smoke, portion, (float) ent.Comp.CloudDuration.TotalSeconds, (int) portion.Volume);
        _audio.PlayPvs(ent.Comp.SpraySound, ent);
    }

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<CEReagentSprayerComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        foreach (var portion in ent.Comp.AvailablePortions)
        {
            args.Verbs.Add(new Verb
            {
                Text = Loc.GetString("ce-reagent-sprayer-verb-portion", ("portion", portion.Int())),
                Category = VerbCategory.CEDeviceSettings,
                Priority = -portion.Int(), // Smallest portion on top
                Disabled = portion == ent.Comp.Portion,
                Act = () =>
                {
                    ent.Comp.Portion = portion;
                    _audio.PlayPvs(ent.Comp.ClickSound, ent);
                },
            });
        }
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<CEReagentSprayerComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        args.PushMarkup(Loc.GetString("ce-reagent-sprayer-examine-portion", ("portion", ent.Comp.Portion.Int())));
    }
}
