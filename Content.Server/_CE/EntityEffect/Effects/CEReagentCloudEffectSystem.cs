using Content.Server.Fluids.EntitySystems;
using Content.Shared._CE.EntityEffect;
using Content.Shared._CE.EntityEffect.Effects;
using Content.Shared.Audio;
using Robust.Shared.Audio.Systems;

namespace Content.Server._CE.EntityEffect.Effects;

// Content.Server._CE.Solution namespace shadows the type otherwise.
using Solution = Content.Shared.Chemistry.Components.Solution;

public sealed partial class CEReagentCloudEffectSystem : CEEntityEffectSystem<ReagentCloud>
{
    [Dependency] private SmokeSystem _smoke = default!;
    [Dependency] private SharedAudioSystem _audio = default!;

    protected override void Effect(ref CEEntityEffectEvent<ReagentCloud> args)
    {
        if (ResolveEffectEntity(args.Args, args.Effect.EffectTarget) is not { } entity)
            return;

        var solution = new Solution();
        foreach (var reagent in args.Effect.Reagents)
        {
            solution.AddReagent(reagent);
        }

        if (solution.Volume <= 0)
            return;

        var coordinates = Transform(entity).Coordinates;
        var smoke = SpawnAtPosition(args.Effect.SmokeProto, coordinates);

        _smoke.StartSmoke(smoke, solution, args.Effect.Duration, (int) solution.Volume);
        _audio.PlayPvs(args.Effect.Sound, coordinates, AudioHelpers.WithVariation(0.125f));
    }
}
