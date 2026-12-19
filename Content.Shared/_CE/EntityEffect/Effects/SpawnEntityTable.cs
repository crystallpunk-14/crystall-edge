using Content.Shared.EntityTable;
using Content.Shared.EntityTable.EntitySelectors;
using Content.Shared.Prototypes;
using Content.Shared.Random.Helpers;
using Content.Shared.Stacks;
using Robust.Shared.Containers;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Shared._CE.EntityEffect.Effects;

/// <summary>
/// Spawns a random roll of an entity table next to the effect's entity: loot, drops and the like.
/// </summary>
public sealed partial class SpawnEntityTable : CEEntityEffectBase<SpawnEntityTable>
{
    public SpawnEntityTable()
    {
        EffectTarget = CEEffectTarget.User;
    }

    [DataField(required: true)]
    public EntityTableSelector Table = default!;

    /// <summary>
    /// Fastest the spawned entities fly apart, each in a random direction. Zero just drops them.
    /// </summary>
    [DataField]
    public float Speed = 2.5f;
}

public sealed partial class CESpawnEntityTableEffectSystem : CEEntityEffectSystem<SpawnEntityTable>
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private EntityTableSystem _entityTable = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedStackSystem _stack = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;

    protected override void Effect(ref CEEntityEffectEvent<SpawnEntityTable> args)
    {
        if (ResolveEffectEntity(args.Args, args.Effect.EffectTarget) is not { } source)
            return;

        // Seeded by tick and entity, so a predicting client rolls the same loot as the server.
        var random = new RobustRandom();
        random.SetSeed(SharedRandomExtensions.HashCodeCombine((int) _timing.CurTick.Value, GetNetEntity(source).Id));

        var counts = new Dictionary<EntProtoId, int>();
        foreach (var id in _entityTable.GetSpawns(args.Effect.Table, random))
        {
            counts[id] = counts.GetValueOrDefault(id) + 1;
        }

        foreach (var (id, count) in counts)
        {
            // Stackable loot drops as one stack.
            if (_proto.Index(id).HasComponent<StackComponent>(EntityManager.ComponentFactory))
            {
                _stack.SetCount((Spawn(source, id, args.Effect.Speed, random), null), count);
                continue;
            }

            for (var i = 0; i < count; i++)
            {
                Spawn(source, id, args.Effect.Speed, random);
            }
        }
    }

    private EntityUid Spawn(EntityUid source, EntProtoId id, float speed, IRobustRandom random)
    {
        var spawned = PredictedSpawnNextToOrDrop(id, source);

        if (speed > 0f && !_container.IsEntityInContainer(spawned) && HasComp<PhysicsComponent>(spawned))
            _physics.SetLinearVelocity(spawned, random.NextVector2(speed * 0.8f, speed));

        return spawned;
    }
}
