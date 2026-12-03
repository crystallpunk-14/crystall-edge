using JetBrains.Annotations;
using Robust.Shared.Timing;

namespace Content.Shared._CE.Breath;

/// <summary>
/// Reads the air of a <see cref="CEBreathComponent"/>. The server decides when the mob is submerged.
/// </summary>
public abstract partial class CESharedBreathSystem : EntitySystem
{
    [Dependency] protected IGameTiming Timing = default!;

    /// <summary>
    /// Seconds of air the mob has left right now.
    /// </summary>
    [PublicAPI]
    public float GetAir(Entity<CEBreathComponent> ent)
    {
        var elapsed = (float) (Timing.CurTime - ent.Comp.UpdatedAt).TotalSeconds;
        return Math.Clamp(ent.Comp.Air + ent.Comp.Rate * elapsed, 0f, ent.Comp.MaxAir);
    }

    /// <summary>
    /// Air left as a fraction of full lungs.
    /// </summary>
    [PublicAPI]
    public float GetAirFraction(Entity<CEBreathComponent> ent)
    {
        return ent.Comp.MaxAir <= 0 ? 1f : GetAir(ent) / ent.Comp.MaxAir;
    }

    /// <summary>
    /// Sets how much air the mob has left right now, keeping it using or regaining air as before.
    /// </summary>
    [PublicAPI]
    public void SetAir(Entity<CEBreathComponent> ent, float air)
    {
        ent.Comp.Air = Math.Clamp(air, 0f, ent.Comp.MaxAir);
        ent.Comp.UpdatedAt = Timing.CurTime;
        Dirty(ent);
    }

    /// <summary>
    /// Starts counting the air from its current value at a new rate.
    /// </summary>
    protected void SetRate(Entity<CEBreathComponent> ent, float rate, bool submerged)
    {
        if (ent.Comp.Rate == rate && ent.Comp.Submerged == submerged)
            return;

        ent.Comp.Air = GetAir(ent);
        ent.Comp.UpdatedAt = Timing.CurTime;
        ent.Comp.Rate = rate;
        ent.Comp.Submerged = submerged;
        Dirty(ent);
    }
}
