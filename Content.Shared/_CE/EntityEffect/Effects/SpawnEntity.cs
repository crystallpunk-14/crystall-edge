using System.Linq;
using System.Numerics;
using Content.Shared.Directions;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.EntityEffect.Effects;

public sealed partial class SpawnEntity : CEEntityEffectBase<SpawnEntity>
{
    [DataField]
    public List<EntProtoId> Spawns = new();

    [DataField]
    public bool Reparent;

    /// <summary>
    /// Spawns as a child of the entity the coordinates are relative to, so it moves along with it.
    /// </summary>
    [DataField]
    public bool Attached;

    [DataField]
    public Vector2 Offset = new(0, 0);

    /// <summary>
    /// Turns the spawned entities to face the effect angle (see <see cref="Radial"/>).
    /// </summary>
    [DataField]
    public bool Rotate;

    public override string EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
    {
        if (Spawns.Count == 0)
            return base.EntityEffectGuidebookText(prototype, entSys);

        var names = Spawns.Select(s => prototype.TryIndex(s, out var proto) ? proto.Name : s.Id);
        return Loc.GetString("ce-entity-effect-guidebook-spawn-entity", ("entities", string.Join(", ", names)));
    }
}

public sealed partial class CESpawnEntityEffectSystem : CEEntityEffectSystem<SpawnEntity>
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    protected override void Effect(ref CEEntityEffectEvent<SpawnEntity> args)
    {
        if (!TryResolveEffectCoordinates(args.Args, args.Effect.EffectTarget, out var coords))
            return;

        if (_net.IsClient)
            return;

        var rotatedOffset = args.Args.Angle.RotateVec(args.Effect.Offset);
        foreach (var spawn in args.Effect.Spawns)
        {
            var spawned = args.Effect.Attached
                ? SpawnAttachedTo(spawn, coords.Offset(rotatedOffset))
                : SpawnAtPosition(spawn, coords.Offset(rotatedOffset));

            if (args.Effect.Reparent && args.Args.Target != null)
                _transform.SetParent(spawned, args.Args.Target.Value);

            if (args.Effect.Rotate)
                _transform.SetWorldRotation(spawned, args.Args.Angle);
        }
    }
}
