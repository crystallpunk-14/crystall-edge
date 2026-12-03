#nullable enable
using System.Numerics;
using Content.Server._CE.Water;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests._CE;

[TestFixture]
public sealed class CEWaterCurrentTest
{
    private static readonly EntProtoId Human = "CEMobHuman";
    private static readonly EntProtoId Item = "CECoinPlatinum10";
    private static readonly EntProtoId RiverBrush = "CEWaterSourceRiver";

    /// <summary>
    /// A flood pouring down a corridor makes a current that carries an item and a human along with it,
    /// and the current dies away once the water comes to rest.
    /// </summary>
    [Test]
    public async Task FloodCarriesItemsAndMobs()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var timing = server.ResolveDependency<IGameTiming>();
        var water = entMan.System<CEWaterSystem>();
        var xforms = entMan.System<SharedTransformSystem>();
        var map = await pair.CreateTestMap();
        Entity<MapGridComponent> grid = (map.Grid.Owner, map.Grid.Comp);

        EntityUid item = default;
        EntityUid human = default;

        await server.WaitPost(() =>
        {
            CEWaterTest.DisableFlow(server.CfgMan);
            CEWaterTest.BuildRoom(entMan, grid, new Box2i(0, 0, 40, 2));

            item = entMan.SpawnEntity(Item, new EntityCoordinates(grid, 6.5f, 1.5f));
            human = entMan.SpawnEntity(Human, new EntityCoordinates(grid, 8.5f, 1.5f));

            // A breach at the west end keeps pouring water in.
            water.SetSource(grid, new Vector2i(1, 1), 1f);
        });

        await pair.RunTicksSync(5);

        var itemStart = 0f;
        var humanStart = 0f;
        await server.WaitAssertion(() =>
        {
            itemStart = xforms.GetWorldPosition(item).X;
            humanStart = xforms.GetWorldPosition(human).X;
        });

        // One simulation step a tick, so the water floods the corridor while bodies are carried.
        for (var tick = 0; tick < timing.TickRate * 4; tick++)
        {
            await server.WaitPost(() => water.SimulateStep());
            await pair.RunTicksSync(1);
        }

        await server.WaitAssertion(() =>
        {
            Assert.That(water.GetMass(grid.Owner, new Vector2i(12, 1)), Is.GreaterThan(0f), "The flood didn't get down the corridor");
            Assert.That(xforms.GetWorldPosition(item).X - itemStart, Is.GreaterThan(1f), "The current didn't carry the item");
            Assert.That(xforms.GetWorldPosition(human).X - humanStart, Is.GreaterThan(0.5f), "The current didn't push the human");

            // Without the breach the water comes to rest and its currents die away.
            water.SetSource(grid.Owner, new Vector2i(1, 1), null);
            CEWaterTest.Settle(water);
            for (var step = 0; step < 100; step++)
            {
                water.SimulateStep();
            }

            Assert.That(water.HasCurrents(grid.Owner), Is.False, "Currents keep flowing in still water");
        });

        await CEWaterTest.ResetFlow(server);
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// A river is endless water that keeps flowing its own way: it carries an item and a swimmer downstream and never
    /// comes to rest. The river brush flows the way it was turned when placed.
    /// </summary>
    [Test]
    public async Task RiverFlowsAndCarries()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var timing = server.ResolveDependency<IGameTiming>();
        var water = entMan.System<CEWaterSystem>();
        var xforms = entMan.System<SharedTransformSystem>();
        var map = await pair.CreateTestMap();
        Entity<MapGridComponent> grid = (map.Grid.Owner, map.Grid.Comp);

        EntityUid item = default;
        EntityUid human = default;
        var brushTile = new Vector2i(3, 6);

        await server.WaitPost(() =>
        {
            CEWaterTest.DisableFlow(server.CfgMan);
            CEWaterTest.BuildRoom(entMan, grid, new Box2i(0, 0, 40, 2));
            // Shares a wall with the river's room: tiles apart from the rest would split the grid.
            CEWaterTest.BuildRoom(entMan, grid, new Box2i(0, 2, 8, 8));

            for (var x = 1; x <= 39; x++)
            {
                water.SetRiver(grid, new Vector2i(x, 1), CEWaterSystem.MaxMass, new Vector2(1.5f, 0f));
            }

            item = entMan.SpawnEntity(Item, new EntityCoordinates(grid, 4.5f, 1.5f));
            human = entMan.SpawnEntity(Human, new EntityCoordinates(grid, 6.5f, 1.5f));

            // Placed facing east, as the spawn menu does when the brush is turned.
            entMan.SpawnAttachedTo(RiverBrush,
                new EntityCoordinates(grid, brushTile.X + 0.5f, brushTile.Y + 0.5f),
                rotation: Direction.East.ToAngle());
        });

        await pair.RunTicksSync(5);

        var itemStart = 0f;
        var humanStart = 0f;
        await server.WaitAssertion(() =>
        {
            itemStart = xforms.GetWorldPosition(item).X;
            humanStart = xforms.GetWorldPosition(human).X;

            Assert.That(water.IsRiver(grid.Owner, brushTile), "The river brush didn't make a river");
            Assert.That(water.TryGetCurrent(grid.Owner, brushTile, out var brushCurrent), "The brush's river doesn't flow");
            Assert.That(brushCurrent.X, Is.GreaterThan(1f), "The brush's river doesn't flow the way the brush faces");
            Assert.That(MathF.Abs(brushCurrent.Y), Is.LessThan(0.01f), "The brush's river flows sideways");
        });

        for (var tick = 0; tick < timing.TickRate * 3; tick++)
        {
            await server.WaitPost(() => water.SimulateStep());
            await pair.RunTicksSync(1);
        }

        await server.WaitAssertion(() =>
        {
            Assert.That(xforms.GetWorldPosition(item).X - itemStart, Is.GreaterThan(2f), "The river didn't carry the item");
            Assert.That(xforms.GetWorldPosition(human).X - humanStart, Is.GreaterThan(1f), "The river didn't carry the swimmer");
            Assert.That(water.GetMass(grid.Owner, new Vector2i(20, 1)), Is.EqualTo(CEWaterSystem.MaxMass).Within(0.01f),
                "The river ran dry");
            Assert.That(water.TryGetCurrent(grid.Owner, new Vector2i(20, 1), out var current) && current.X > 1f,
                "The river stopped flowing");
        });

        await CEWaterTest.ResetFlow(server);
        await pair.CleanReturnAsync();
    }
}
