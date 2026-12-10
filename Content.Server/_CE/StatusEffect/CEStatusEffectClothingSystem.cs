using Content.Shared._CE.StatusEffect.Clothing;
using Content.Shared.Clothing.Components;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.StatusEffectNew;

namespace Content.Server._CE.StatusEffect;

/// <summary>
/// Handles <see cref="CEStatusEffectClothingComponent"/>.
/// </summary>
public sealed partial class CEStatusEffectClothingSystem : EntitySystem
{
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    [SubscribeLocalEvent]
    private void OnEquipped(Entity<CEStatusEffectClothingComponent> ent, ref GotEquippedEvent args)
    {
        if (IsWornSlot(ent, args.SlotFlags))
            _statusEffects.TrySetStatusEffectDuration(args.EquipTarget, ent.Comp.StatusEffect);
    }

    [SubscribeLocalEvent]
    private void OnUnequipped(Entity<CEStatusEffectClothingComponent> ent, ref GotUnequippedEvent args)
    {
        if (IsWornSlot(ent, args.SlotFlags) && !TerminatingOrDeleted(args.EquipTarget))
            _statusEffects.TryRemoveStatusEffect(args.EquipTarget, ent.Comp.StatusEffect);
    }

    // Carrying the item in a pocket or another storage slot is not wearing it.
    private bool IsWornSlot(EntityUid uid, SlotFlags slot)
    {
        return TryComp<ClothingComponent>(uid, out var clothing) && (clothing.Slots & slot) != 0;
    }
}
