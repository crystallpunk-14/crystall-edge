using Content.Shared.Inventory.Events;

namespace Content.Shared._CE.PulseAmulet;

public sealed partial class CEPulseAmuletSystem : EntitySystem
{
    [SubscribeLocalEvent]
    private void OnEquipped(Entity<CEPulseAmuletComponent> ent, ref GotEquippedEvent args)
    {
        ent.Comp.Wearer = args.EquipTarget;
        Dirty(ent);
    }

    [SubscribeLocalEvent]
    private void OnUnequipped(Entity<CEPulseAmuletComponent> ent, ref GotUnequippedEvent args)
    {
        ent.Comp.Wearer = null;
        Dirty(ent);
    }
}
