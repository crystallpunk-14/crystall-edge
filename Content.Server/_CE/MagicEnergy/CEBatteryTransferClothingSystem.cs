using Content.Shared._CE.MagicEnergy.Components;
using Content.Shared.Clothing.Components;
using Content.Shared.Power.Components;
using Content.Shared.Power.EntitySystems;

namespace Content.Server._CE.MagicEnergy;

public sealed partial class CEBatteryTransferClothingSystem : EntitySystem
{
    [Dependency] private SharedBatterySystem _battery = default!;
    [Dependency] private EntityQuery<BatteryComponent> _batteryQuery = default!;

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<CEBatteryTransferClothingComponent> ent, ref MapInitEvent args)
    {
        // A battery spawned empty never leaves its default state, which breaks BatteryVisuals
        if (_batteryQuery.TryComp(ent, out var battery))
            _battery.UpdateState((ent.Owner, battery));
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<CEBatteryTransferClothingComponent, ClothingComponent, BatteryComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var transfer, out var clothing, out var battery, out var xform))
        {
            // Only while worn: hands and pockets don't count
            if (clothing.InSlotFlag is not { } slot || (clothing.Slots & slot) == 0)
                continue;

            var wearer = xform.ParentUid;
            if (!_batteryQuery.TryComp(wearer, out var wearerBattery))
                continue;

            var wearerCharge = _battery.GetCharge((wearer, wearerBattery));
            var amount = MathF.Min(transfer.Rate * frameTime, wearerBattery.MaxCharge - wearerCharge);
            amount = MathF.Min(amount, _battery.GetCharge((uid, battery)));

            if (amount <= 0f)
                continue;

            _battery.UseCharge((uid, battery), amount);
            // SetCharge instead of ChangeCharge: it never raises the overcharge event
            _battery.SetCharge((wearer, wearerBattery), wearerCharge + amount);
        }
    }
}
