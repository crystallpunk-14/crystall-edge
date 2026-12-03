#nullable enable
using Content.Server._CE.Breath;
using Content.Server._CE.Water;
using Content.Shared._CE.Breath;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests._CE;

[TestFixture]
public sealed class CEBreathTest
{
    private static readonly EntProtoId Human = "CEMobHuman";

    /// <summary>
    /// Under a full tile of water a human uses up its air, suffocates once it runs out, and catches its breath again
    /// on dry land.
    /// </summary>
    [Test]
    public async Task HoldingBreathUnderWater()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var timing = server.ResolveDependency<IGameTiming>();
        var map = await pair.CreateTestMap();
        Entity<MapGridComponent> grid = (map.Grid.Owner, map.Grid.Comp);

        var water = entMan.System<CEWaterSystem>();
        var breath = entMan.System<CEBreathSystem>();

        EntityUid human = default;

        await server.WaitPost(() =>
        {
            CEWaterTest.DisableFlow(server.CfgMan);
            CEWaterTest.BuildRoom(entMan, grid, new Box2i(0, 0, 8, 2));
            for (var x = 4; x <= 7; x++)
            {
                water.SetDepth(grid, new Vector2i(x, 1), 7);
            }

            human = entMan.SpawnEntity(Human, new EntityCoordinates(grid, 1.5f, 1.5f));
        });

        await pair.RunTicksSync(timing.TickRate);

        await server.WaitAssertion(() =>
        {
            var comp = entMan.GetComponent<CEBreathComponent>(human);
            Assert.That(comp.Submerged, Is.False, "Submerged on dry land");
            Assert.That(breath.GetAir((human, comp)), Is.EqualTo(comp.MaxAir), "Lungs not full on dry land");
        });

        await server.WaitPost(() => Teleport(entMan, human, new EntityCoordinates(grid, 5.5f, 1.5f)));
        await pair.RunTicksSync(timing.TickRate * 2);

        await server.WaitAssertion(() =>
        {
            var comp = entMan.GetComponent<CEBreathComponent>(human);
            Assert.That(comp.Submerged, Is.True, "Not submerged in full water");
            Assert.That(breath.GetAir((human, comp)), Is.LessThan(comp.MaxAir), "Air isn't used up under water");
            Assert.That(GetAsphyxiation(entMan, human), Is.EqualTo(FixedPoint2.Zero), "Suffocating with air left");

            breath.SetAir((human, comp), 0.5f);
        });

        await pair.RunTicksSync(timing.TickRate * 3);

        FixedPoint2 suffocation = default;
        await server.WaitAssertion(() =>
        {
            suffocation = GetAsphyxiation(entMan, human);
            Assert.That(suffocation, Is.GreaterThan(FixedPoint2.Zero), "No suffocation damage without air");
        });

        await server.WaitPost(() => Teleport(entMan, human, new EntityCoordinates(grid, 1.5f, 1.5f)));
        await pair.RunTicksSync(timing.TickRate * 2);

        await server.WaitAssertion(() =>
        {
            var comp = entMan.GetComponent<CEBreathComponent>(human);
            Assert.That(comp.Submerged, Is.False, "Still submerged on dry land");
            Assert.That(breath.GetAir((human, comp)), Is.GreaterThan(10f), "Air doesn't come back on dry land");
            Assert.That(GetAsphyxiation(entMan, human), Is.LessThanOrEqualTo(suffocation), "Still suffocating on dry land");
        });

        await CEWaterTest.ResetFlow(server);
        await pair.CleanReturnAsync();
    }

    private static FixedPoint2 GetAsphyxiation(IEntityManager entMan, EntityUid uid)
    {
        var damage = entMan.System<DamageableSystem>().GetAllDamage(uid);
        return damage.DamageDict.TryGetValue("Asphyxiation", out var value) ? value : FixedPoint2.Zero;
    }

    private static void Teleport(IEntityManager entMan, EntityUid uid, EntityCoordinates coords)
    {
        entMan.System<SharedTransformSystem>().SetCoordinates(uid, coords);
        entMan.System<SharedPhysicsSystem>().WakeBody(uid);
    }
}
