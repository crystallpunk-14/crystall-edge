#nullable enable
using Content.Server._CE.Swimming;
using Content.Server._CE.Water;
using Content.Shared._CE.Swimming;
using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared.Gravity;
using Content.Shared.Movement.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests._CE;

[TestFixture]
public sealed class CESwimmingTest
{
    private static readonly EntProtoId Human = "CEMobHuman";

    /// <summary>
    /// A human walking into deep water starts swimming (weightless, no z-gravity, slower, with swim actions)
    /// and gets everything back on dry land.
    /// </summary>
    [Test]
    public async Task DeepWaterMakesSwim()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var timing = server.ResolveDependency<IGameTiming>();
        var map = await pair.CreateTestMap();
        Entity<MapGridComponent> grid = (map.Grid.Owner, map.Grid.Comp);

        var water = entMan.System<CEWaterSystem>();
        var swimming = entMan.System<CESwimmingSystem>();
        var gravity = entMan.System<SharedGravitySystem>();

        EntityUid human = default;
        var landWeightlessModifier = 0f;

        await server.WaitPost(() =>
        {
            CEWaterTest.DisableFlow(server.CfgMan);

            var gravityComp = entMan.EnsureComponent<GravityComponent>(grid);
            entMan.System<Content.Server.Gravity.GravitySystem>().EnableGravity(grid, gravityComp);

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
            Assert.That(swimming.IsSwimming(human), Is.False, "Swimming on dry land");
            Assert.That(gravity.IsWeightless(human), Is.False, "Weightless on dry land");
            landWeightlessModifier = entMan.GetComponent<MovementSpeedModifierComponent>(human).WeightlessModifier;
        });

        await server.WaitPost(() => Teleport(entMan, human, new EntityCoordinates(grid, 5.5f, 1.5f)));
        await pair.RunTicksSync(timing.TickRate);

        EntityUid? upAction = null;
        await server.WaitAssertion(() =>
        {
            Assert.That(swimming.IsSwimming(human), Is.True, "Not swimming in deep water");
            Assert.That(gravity.IsWeightless(human), Is.True, "Not weightless in deep water");
            Assert.That(entMan.GetComponent<CEZPhysicsComponent>(human).GravityMultiplier, Is.Zero, "Z-gravity still pulls the swimmer");
            Assert.That(entMan.GetComponent<MovementSpeedModifierComponent>(human).WeightlessModifier, Is.LessThan(landWeightlessModifier),
                "Water doesn't slow the swimmer down");

            var swimmer = entMan.GetComponent<CESwimmerComponent>(human);
            Assert.That(entMan.EntityExists(swimmer.UpActionEntity), "No swim up action in water");
            Assert.That(entMan.EntityExists(swimmer.DownActionEntity), "No dive action in water");
            upAction = swimmer.UpActionEntity;
        });

        await server.WaitPost(() => Teleport(entMan, human, new EntityCoordinates(grid, 1.5f, 1.5f)));
        await pair.RunTicksSync(timing.TickRate);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.HasComponent<CESwimmerComponent>(human), Is.False, "Still swimming on dry land");
            Assert.That(gravity.IsWeightless(human), Is.False, "Still weightless on dry land");
            Assert.That(entMan.GetComponent<CEZPhysicsComponent>(human).GravityMultiplier, Is.EqualTo(1f), "Z-gravity not restored");
            Assert.That(entMan.GetComponent<MovementSpeedModifierComponent>(human).WeightlessModifier,
                Is.EqualTo(landWeightlessModifier).Within(0.001f), "Water slowdown left on dry land");
            Assert.That(entMan.EntityExists(upAction), Is.False, "Swim actions left on dry land");
        });

        await CEWaterTest.ResetFlow(server);
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Deep water on two z-levels with no floor between them is a column: the swimmer dives to the bottom level and
    /// swims back up, and can't dive through the bottom.
    /// </summary>
    [Test]
    public async Task SwimmingThroughWaterColumn()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var timing = server.ResolveDependency<IGameTiming>();

        var water = entMan.System<CEWaterSystem>();
        var swimming = entMan.System<CESwimmingSystem>();
        var xformSystem = entMan.System<SharedTransformSystem>();

        Entity<MapGridComponent> upper = default;
        Entity<MapGridComponent> lower = default;
        EntityUid human = default;
        var column = new Vector2i(2, 1);

        await server.WaitPost(() =>
        {
            CEWaterTest.DisableFlow(server.CfgMan);
            var levels = CEWaterTest.CreateZLevels(entMan, 2);
            upper = levels[0];
            lower = levels[1];

            CEWaterTest.BuildRoom(entMan, lower, new Box2i(1, 0, 3, 2));
            CEWaterTest.BuildRoom(entMan, upper, new Box2i(1, 0, 3, 2));
            CEWaterTest.RemoveTile(entMan, upper, column);

            water.SetDepth(lower, column, 7);
            water.SetDepth(upper, column, 7);

            human = entMan.SpawnEntity(Human, new EntityCoordinates(upper, column.X + 0.5f, column.Y + 0.5f));
        });

        // A moving body looks up its floor; a freshly spawned one doesn't.
        await server.WaitPost(() => Teleport(entMan, human, new EntityCoordinates(upper, column.X + 0.4f, column.Y + 0.4f)));
        await pair.RunTicksSync(timing.TickRate);

        await server.WaitAssertion(() =>
        {
            Assert.That(swimming.IsSwimming(human), Is.True, "Not swimming at the top of the column");
        });

        await server.WaitPost(() => entMan.EventBus.RaiseLocalEvent(human, new CESwimActionDown()));
        await pair.RunTicksSync(timing.TickRate * 3);

        await server.WaitAssertion(() =>
        {
            Assert.That(xformSystem.GetMap(human), Is.EqualTo(lower.Owner), "Didn't dive down the water column");
            Assert.That(swimming.IsSwimming(human), Is.True, "Stopped swimming after diving");
        });

        await server.WaitPost(() => entMan.EventBus.RaiseLocalEvent(human, new CESwimActionUp()));
        await pair.RunTicksSync(timing.TickRate * 3);

        await server.WaitAssertion(() =>
        {
            Assert.That(xformSystem.GetMap(human), Is.EqualTo(upper.Owner), "Didn't swim back up the water column");
        });

        await server.WaitPost(() => entMan.EventBus.RaiseLocalEvent(human, new CESwimActionDown()));
        await pair.RunTicksSync(timing.TickRate * 3);
        await server.WaitPost(() => entMan.EventBus.RaiseLocalEvent(human, new CESwimActionDown()));
        await pair.RunTicksSync(timing.TickRate * 3);

        await server.WaitAssertion(() =>
        {
            Assert.That(xformSystem.GetMap(human), Is.EqualTo(lower.Owner), "Swimmer went through the bottom of the column");
            Assert.That(swimming.IsSwimming(human), Is.True, "Stopped swimming at the bottom");
        });

        await CEWaterTest.ResetFlow(server);
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// A pool filled to the brim has a surface on the level above: the swimmer swims up to it, keeps swimming there,
    /// and climbs out onto the shore of the upper level.
    /// </summary>
    [Test]
    public async Task SwimmingUpToSurface()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var timing = server.ResolveDependency<IGameTiming>();

        var water = entMan.System<CEWaterSystem>();
        var swimming = entMan.System<CESwimmingSystem>();
        var xformSystem = entMan.System<SharedTransformSystem>();

        Entity<MapGridComponent> upper = default;
        Entity<MapGridComponent> lower = default;
        EntityUid human = default;

        await server.WaitPost(() =>
        {
            CEWaterTest.DisableFlow(server.CfgMan);
            var levels = CEWaterTest.CreateZLevels(entMan, 2);
            upper = levels[0];
            lower = levels[1];

            // A full pool below, open from above except for the shore at its end.
            CEWaterTest.BuildRoom(entMan, lower, new Box2i(0, 0, 6, 2));
            for (var x = 1; x <= 5; x++)
            {
                water.SetDepth(lower, new Vector2i(x, 1), 7);
            }

            CEWaterTest.FillTiles(entMan, upper, new Box2i(0, 0, 6, 2));
            for (var x = 1; x <= 3; x++)
            {
                CEWaterTest.RemoveTile(entMan, upper, new Vector2i(x, 1));
            }

            human = entMan.SpawnEntity(Human, new EntityCoordinates(lower, 2.5f, 1.5f));
        });

        await server.WaitPost(() => Teleport(entMan, human, new EntityCoordinates(lower, 2.4f, 1.4f)));
        await pair.RunTicksSync(timing.TickRate);

        await server.WaitAssertion(() => Assert.That(swimming.IsSwimming(human), Is.True, "Not swimming in the full pool"));

        await server.WaitPost(() => entMan.EventBus.RaiseLocalEvent(human, new CESwimActionUp()));
        await pair.RunTicksSync(timing.TickRate * 4);

        await server.WaitAssertion(() =>
        {
            Assert.That(xformSystem.GetMap(human), Is.EqualTo(upper.Owner), "Didn't swim up to the surface");
            Assert.That(swimming.IsSwimming(human), Is.True, "Stopped swimming at the surface");
        });

        await server.WaitPost(() => Teleport(entMan, human, new EntityCoordinates(upper, 5.5f, 1.5f)));
        await pair.RunTicksSync(timing.TickRate * 2);

        await server.WaitAssertion(() =>
        {
            Assert.That(swimming.IsSwimming(human), Is.False, "Still swimming on the shore");
            Assert.That(xformSystem.GetMap(human), Is.EqualTo(upper.Owner), "Fell off the shore of the upper level");
        });

        await CEWaterTest.ResetFlow(server);
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Z-gravity doesn't pull ghosts, so water doesn't touch them: a ghost passing through deep water doesn't swim
    /// and doesn't sink through the z-levels afterwards.
    /// </summary>
    [Test]
    public async Task GhostDoesNotSwim()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var timing = server.ResolveDependency<IGameTiming>();

        var water = entMan.System<CEWaterSystem>();
        var xformSystem = entMan.System<SharedTransformSystem>();

        Entity<MapGridComponent> upper = default;
        EntityUid ghost = default;

        await server.WaitPost(() =>
        {
            CEWaterTest.DisableFlow(server.CfgMan);
            var levels = CEWaterTest.CreateZLevels(entMan, 2);
            upper = levels[0];
            CEWaterTest.FillTiles(entMan, levels[1], new Box2i(0, 0, 8, 2));
            CEWaterTest.FillTiles(entMan, upper, new Box2i(0, 0, 8, 2));
            for (var x = 4; x <= 7; x++)
            {
                water.SetDepth(upper, new Vector2i(x, 1), 7);
            }

            ghost = entMan.SpawnEntity("AdminObserver", new EntityCoordinates(upper, 1.5f, 1.5f));
        });

        for (var x = 1.5f; x <= 7.5f; x += 1f)
        {
            var px = x;
            await server.WaitPost(() => Teleport(entMan, ghost, new EntityCoordinates(upper, px, 1.5f)));
            await pair.RunTicksSync(15);
            await server.WaitAssertion(() => Assert.That(entMan.HasComponent<CESwimmerComponent>(ghost), Is.False, $"Ghost swims at x={px}"));
        }

        await server.WaitPost(() => Teleport(entMan, ghost, new EntityCoordinates(upper, 1.5f, 1.5f)));
        await pair.RunTicksSync(timing.TickRate * 3);

        await server.WaitAssertion(() =>
        {
            var zPhys = entMan.GetComponent<CEZPhysicsComponent>(ghost);
            Assert.That(xformSystem.GetMap(ghost), Is.EqualTo(upper.Owner), "Ghost sank to another z-level");
            Assert.That(zPhys.Velocity, Is.Zero, "Ghost keeps drifting vertically");
            Assert.That(zPhys.LocalPosition, Is.Zero, "Ghost moved vertically");
        });

        await CEWaterTest.ResetFlow(server);
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Contacts and the floor cache only update for moving bodies, and a teleport alone doesn't wake one up.
    /// </summary>
    private static void Teleport(IEntityManager entMan, EntityUid uid, EntityCoordinates coords)
    {
        entMan.System<SharedTransformSystem>().SetCoordinates(uid, coords);
        entMan.System<SharedPhysicsSystem>().WakeBody(uid);
    }
}
