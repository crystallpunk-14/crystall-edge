using Content.Shared._CE.Roles;
using Content.Shared.Mind;
using Content.Shared.Roles;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.EntityEffect.Conditions;

/// <summary>
/// Passes when the current secret role of the entity's mind is one of <see cref="Roles"/>.
/// Mind roles aren't networked, so the client always fails it and leaves the decision to the server.
/// </summary>
public sealed partial class HasSecretRole : CEEntityConditionBase<HasSecretRole>
{
    [DataField(required: true)]
    public List<ProtoId<CESecretRolePrototype>> Roles = new();
}

public sealed partial class CEHasSecretRoleConditionSystem : CEEntityConditionSystem<HasSecretRole>
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedRoleSystem _role = default!;

    protected override void Condition(ref CEEntityConditionEvent<HasSecretRole> args)
    {
        if (_net.IsClient)
            return;

        if (!_mind.TryGetMind(args.Entity, out var mindId, out var mind) ||
            !_role.MindHasRole<CESecretRoleComponent>((mindId, mind), out var roleEnt))
            return;

        args.Result = roleEnt.Value.Comp2.Role is { } role && args.Condition.Roles.Contains(role);
    }
}
