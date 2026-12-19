using Content.Shared._CE.MobSpawn;
using Content.Shared._CE.Murk;
using Content.Shared._CE.Murk.Components;
using Content.Shared._CE.MurkShield;
using Content.Shared.Power;

namespace Content.Server._CE.MurkShield;

public sealed partial class CEMurkShieldSystem : EntitySystem
{
    [Dependency] private CESharedMurkSystem _murk = default!;

    [SubscribeLocalEvent]
    private void OnPowerChanged(Entity<CEMurkShieldGeneratorComponent> ent, ref PowerChangedEvent args)
    {
        if (TryComp<CEMurkSourceComponent>(ent, out var source))
            _murk.SetSourceActive((ent, source), args.Powered);

        if (TryComp<CEMurkBoundaryComponent>(ent, out var boundary))
            _murk.SetBoundaryActive((ent, boundary), args.Powered);

        if (TryComp<CEMobSpawnSuppressorComponent>(ent, out var suppressor))
            suppressor.Enabled = args.Powered;
    }
}
