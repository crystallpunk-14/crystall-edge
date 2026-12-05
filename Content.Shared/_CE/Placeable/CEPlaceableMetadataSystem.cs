using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Placeable;

public sealed partial class CEPlaceableMetadataSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private MetaDataSystem _metaData = default!;

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<CEPlaceableMetadataComponent> ent, ref MapInitEvent args)
    {
        if (!TryComp<CEPlaceableComponent>(ent, out var placeable)
            || !_proto.Resolve(placeable.Prototype, out var placed))
            return;

        _metaData.SetEntityName(ent, Loc.GetString(ent.Comp.Name, ("name", placed.Name)));
    }
}
