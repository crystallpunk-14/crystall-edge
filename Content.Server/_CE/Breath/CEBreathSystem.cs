using Content.Server._CE.Water;
using Content.Shared._CE.Breath;
using Content.Shared._CE.Water;
using Content.Shared.Damage.Systems;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;

namespace Content.Server._CE.Breath;

/// <summary>
/// A mob in a tile filled with water to the top (depth 7) holds its breath; when the air runs out it suffocates.
/// </summary>
public sealed partial class CEBreathSystem : CESharedBreathSystem
{
    [Dependency] private CEWaterSystem _water = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    /// <summary>
    /// Water this full covers a mob's head.
    /// </summary>
    public const float SubmergedMass = (CEWaterChunk.MaxDepth - 0.5f) / CEWaterChunk.MaxDepth;

    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(0.25);
    private TimeSpan _nextCheck;

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<CEBreathComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.Air = ent.Comp.MaxAir;
        ent.Comp.Rate = 0;
        ent.Comp.UpdatedAt = Timing.CurTime;
        Dirty(ent);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (Timing.CurTime < _nextCheck)
            return;

        _nextCheck = Timing.CurTime + CheckInterval;

        var query = EntityQueryEnumerator<CEBreathComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var breath, out var xform))
        {
            UpdateBreath((uid, breath), xform);
        }
    }

    private void UpdateBreath(Entity<CEBreathComponent> ent, TransformComponent xform)
    {
        // The dead don't breathe.
        if (_mobState.IsDead(ent))
        {
            SetRate(ent, 0, false);
            return;
        }

        var submerged = _water.GetMass(ent, xform) >= SubmergedMass;
        var air = GetAir(ent);

        float rate;
        if (submerged)
            rate = air > 0 ? -ent.Comp.DrainRate : 0;
        else
            rate = air < ent.Comp.MaxAir ? ent.Comp.RecoverRate : 0;

        SetRate(ent, rate, submerged);

        if (!submerged || air > 0)
        {
            ent.Comp.Suffocating = false;
            return;
        }

        if (!ent.Comp.Suffocating)
        {
            ent.Comp.Suffocating = true;
            ent.Comp.NextDamage = Timing.CurTime;
            _popup.PopupEntity(Loc.GetString("ce-breath-suffocating"), ent, ent, PopupType.LargeCaution);
        }

        if (Timing.CurTime < ent.Comp.NextDamage)
            return;

        ent.Comp.NextDamage = Timing.CurTime + ent.Comp.DamageInterval;
        _damageable.TryChangeDamage(ent.Owner, ent.Comp.SuffocationDamage, interruptsDoAfters: false);
    }
}
