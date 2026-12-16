using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared._CE.ZLevels.Core.EntitySystems;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.EntityEffect.Effects;

public sealed partial class AddZVelocity : CEEntityEffectBase<AddZVelocity>
{
    [DataField(required: true)]
    public float Speed = 0f;

    [DataField]
    public bool RequiresGround = false;

    /// <summary>
    /// Cancel the current falling speed before adding <see cref="Speed"/>.
    /// </summary>
    [DataField]
    public bool ResetFall = false;

    public override string EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys) =>
        EntityEffectGuidebookText(prototype, entSys, 1f);

    public override string EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys, float power) =>
        Loc.GetString("ce-entity-effect-guidebook-add-z-velocity", ("speed", Math.Round((double) (Speed * power), 1)));
}

public sealed partial class CEAddZVelocitySystem : CEEntityEffectSystem<AddZVelocity>
{
    [Dependency] private CESharedZLevelsSystem _zLevel = default!;
    [Dependency] private EntityQuery<CEZPhysicsComponent> _zPhysicsQuery = default!;

    protected override void Effect(ref CEEntityEffectEvent<AddZVelocity> args)
    {
        if (ResolveEffectEntity(args.Args, args.Effect.EffectTarget) is not { } entity)
            return;

        if (args.Effect.RequiresGround)
        {
            if (_zLevel.DistanceToGround(entity) > 0.1f)
                return;
        }

        if (args.Effect.ResetFall && _zPhysicsQuery.TryComp(entity, out var zPhysics) && zPhysics.Velocity < 0)
            _zLevel.SetZVelocity((entity, zPhysics), 0f);

        _zLevel.AddZVelocity(entity, args.Effect.Speed * args.Args.Power);
    }
}
