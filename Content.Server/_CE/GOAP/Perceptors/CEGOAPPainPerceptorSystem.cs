using Content.Shared._CE.GOAP.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Examine;
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Systems;
using Robust.Shared.Analyzers;

namespace Content.Server._CE.GOAP.Perceptors;

/// <summary>
/// Pain perception. Whenever the NPC takes damage from a known source, that source is added
/// to the knowledge store. Lets mobs react to attackers they didn't visually spot first.
/// Optionally also remembers whoever hits an ally the NPC can see.
/// </summary>
[RegisterComponent]
public sealed partial class CEGOAPPainPerceptorComponent : Component
{
    /// <summary>
    /// How long an attacker is remembered. Falls back to the agent's memory duration if null.
    /// </summary>
    [DataField]
    public TimeSpan? MemoryDuration;

    /// <summary>
    /// How far the NPC sees a member of a friendly faction being hit and remembers the attacker as if it was hit
    /// itself. Zero doesn't care.
    /// </summary>
    [DataField]
    public float AllyRange;
}

public sealed partial class CEGOAPPainPerceptorSystem : EntitySystem
{
    [Dependency] private CEGOAPSystem _goap = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private NpcFactionSystem _faction = default!;

    [Dependency] private EntityQuery<NpcFactionMemberComponent> _factionQuery = default!;

    private readonly HashSet<Entity<CEGOAPPainPerceptorComponent>> _witnesses = new();

    /// <summary>
    /// The widest <see cref="CEGOAPPainPerceptorComponent.AllyRange"/> a witness is looked up in.
    /// </summary>
    private const float MaxAllyRange = 16f;

    [SubscribeLocalEvent]
    private void OnDamaged(Entity<CEGOAPPainPerceptorComponent> ent, ref DamageDealtEvent args)
    {
        if (args.Origin is not { } source || source == ent.Owner)
            return;

        if (!TryComp<CEGOAPComponent>(ent, out var goap))
            return;

        _goap.Remember((ent.Owner, goap), source, Transform(source).Coordinates, ent.Comp.MemoryDuration);
    }

    [SubscribeLocalEvent]
    private void OnFactionMemberDamaged(Entity<NpcFactionMemberComponent> victim, ref DamageDealtEvent args)
    {
        if (args.Origin is not { } source || source == victim.Owner || args.Damage.GetTotal() <= 0)
            return;

        _witnesses.Clear();
        _lookup.GetEntitiesInRange(Transform(victim).Coordinates, MaxAllyRange, _witnesses);

        var position = Transform(victim).Coordinates;
        foreach (var witness in _witnesses)
        {
            var range = witness.Comp.AllyRange;
            if (range <= 0f ||
                witness.Owner == victim.Owner ||
                witness.Owner == source ||
                !Friendly(witness, victim) ||
                // Allies catch each other by accident, that's no reason to fight.
                Friendly(witness, source) ||
                !Transform(witness).Coordinates.TryDistance(EntityManager, position, out var distance) ||
                distance > range ||
                !_examine.InRangeUnOccluded(witness, victim, range + 0.5f))
                continue;

            _goap.Remember(witness.Owner, source, Transform(source).Coordinates, witness.Comp.MemoryDuration);
        }
    }

    private bool Friendly(EntityUid uid, EntityUid other)
    {
        return _factionQuery.TryComp(uid, out var faction) &&
               _factionQuery.TryComp(other, out var otherFaction) &&
               _faction.IsEntityFriendly((uid, faction), (other, otherFaction));
    }
}
