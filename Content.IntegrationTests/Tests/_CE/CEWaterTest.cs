#nullable enable
using System;
using System.Collections.Generic;
using System.Numerics;
using Content.Server._CE.Water;
using Content.Server._CE.ZLevels.Core;
using Content.Shared.CCVar;
using Robust.Shared.Configuration;
using Robust.Shared.GameObjects;
using Robust.Shared.IoC;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.UnitTesting;

namespace Content.IntegrationTests.Tests._CE;

[TestFixture]
public sealed class CEWaterTest
{
    private static readonly EntProtoId Wall = "CEWallStoneBrick";
    private const string Plating = "Plating";
    private const int MaxSteps = 5000;

    /// <summary>
    /// Water poured in a closed room levels out over the whole floor and none of it is lost.
    /// </summary>
    [Test]
    public async Task WaterLevelsOutAndKeepsItsVolume()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var water = entMan.System<CEWaterSystem>();
        var map = await pair.CreateTestMap();
        var grid = map.Grid.Owner;

        await server.WaitPost(() =>
        {
            DisableFlow(server.CfgMan);
            BuildRoom(entMan, (grid, map.Grid.Comp), new Box2i(0, 0, 6, 6));
            for (var x = 1; x <= 5; x++)
            {
                water.SetDepth(grid, new Vector2i(x, 3), 7);
            }
        });

        await server.WaitAssertion(() =>
        {
            Settle(water);

            Assert.That(water.GetTotalMass(grid), Is.EqualTo(5f).Within(0.01f), "Water appeared or vanished while spreading");

            var min = float.MaxValue;
            var max = 0f;
            for (var x = 1; x <= 5; x++)
            {
                for (var y = 1; y <= 5; y++)
                {
                    var mass = water.GetMass(grid, new Vector2i(x, y));
                    min = MathF.Min(min, mass);
                    max = MathF.Max(max, mass);
                }
            }

            Assert.That(min, Is.GreaterThan(0.15f), "Water didn't reach every corner of the room");
            Assert.That(max - min, Is.LessThan(0.03f), "Water didn't level out");
            Assert.That(water.GetMass(grid, new Vector2i(0, 3)), Is.Zero, "Water got into a wall");
        });

        await ResetFlow(server);
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// A little water poured on a big floor spreads into a puddle and stays there: none of it disappears.
    /// </summary>
    [Test]
    public async Task SpreadWaterStaysAsPuddle()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var water = entMan.System<CEWaterSystem>();
        var map = await pair.CreateTestMap();
        var grid = map.Grid.Owner;

        await server.WaitPost(() =>
        {
            DisableFlow(server.CfgMan);
            BuildRoom(entMan, (grid, map.Grid.Comp), new Box2i(0, 0, 16, 16));
            water.SetDepth(grid, new Vector2i(8, 8), 7);
        });

        await server.WaitAssertion(() =>
        {
            Settle(water);

            Assert.That(water.GetTotalMass(grid), Is.EqualTo(1f).Within(0.01f), "Spreading water disappeared");

            var visible = 0;
            for (var x = 1; x <= 15; x++)
            {
                for (var y = 1; y <= 15; y++)
                {
                    if (water.GetDepth(grid, new Vector2i(x, y)) > 0)
                        visible++;
                }
            }

            Assert.That(visible, Is.GreaterThanOrEqualTo(4), "Water didn't spread into a puddle");
            Assert.That(water.GetDepth(grid, new Vector2i(8, 8)), Is.GreaterThan(0), "The puddle vanished from where the water was poured");
        });

        await ResetFlow(server);
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// An endless source fills the room it is in to its own level, and swallows water above that level.
    /// </summary>
    [Test]
    public async Task EndlessSourceKeepsItsLevel()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var water = entMan.System<CEWaterSystem>();
        var map = await pair.CreateTestMap();
        var grid = map.Grid.Owner;
        var source = new Vector2i(1, 1);

        await server.WaitPost(() =>
        {
            DisableFlow(server.CfgMan);
            BuildRoom(entMan, (grid, map.Grid.Comp), new Box2i(0, 0, 8, 2));

            // A flood at the far end, deeper than the source holds.
            for (var x = 5; x <= 7; x++)
            {
                water.SetDepth(grid, new Vector2i(x, 1), 7);
            }

            water.SetSource(grid, source, 4f / 7f);
        });

        await server.WaitAssertion(() =>
        {
            Settle(water);

            Assert.That(water.IsSource(grid, source));
            for (var x = 1; x <= 7; x++)
            {
                Assert.That(water.GetMass(grid, new Vector2i(x, 1)), Is.EqualTo(4f / 7f).Within(0.06f),
                    $"Water at {x},1 didn't settle at the source's level");
            }
        });

        // Taking water away: the source refills it.
        await server.WaitPost(() =>
        {
            for (var x = 2; x <= 7; x++)
            {
                water.SetDepth(grid, new Vector2i(x, 1), 0);
            }
        });

        await server.WaitAssertion(() =>
        {
            Settle(water);

            Assert.That(water.GetMass(grid, new Vector2i(7, 1)), Is.EqualTo(4f / 7f).Within(0.06f), "The source didn't refill the room");
        });

        await ResetFlow(server);
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// The ocean brush from the spawn menu turns its tile into a full endless source and removes itself.
    /// </summary>
    [Test]
    public async Task OceanBrushMakesSource()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var water = entMan.System<CEWaterSystem>();
        var map = await pair.CreateTestMap();
        var grid = map.Grid.Owner;
        var tile = new Vector2i(2, 1);
        EntityUid brush = default;

        await server.WaitPost(() =>
        {
            DisableFlow(server.CfgMan);
            BuildRoom(entMan, (grid, map.Grid.Comp), new Box2i(0, 0, 4, 2));
            brush = entMan.SpawnEntity("CEWaterSourceOcean", new EntityCoordinates(grid, tile.X + 0.5f, tile.Y + 0.5f));
        });

        await pair.RunTicksSync(2);

        await server.WaitAssertion(() =>
        {
            Assert.That(water.IsSource(grid, tile), "The ocean brush didn't make a source");
            Assert.That(water.GetDepth(grid, tile), Is.EqualTo(7));
            Assert.That(entMan.Deleted(brush), "The ocean brush stayed after placing");
        });

        await ResetFlow(server);
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Water flows around the end of a wall into the other half of the room.
    /// </summary>
    [Test]
    public async Task WaterFlowsAroundWall()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var water = entMan.System<CEWaterSystem>();
        var map = await pair.CreateTestMap();
        var grid = map.Grid.Owner;

        await server.WaitPost(() =>
        {
            DisableFlow(server.CfgMan);
            BuildRoom(entMan, (grid, map.Grid.Comp), new Box2i(0, 0, 8, 4));

            // A wall across the room with a gap at the top.
            entMan.SpawnEntity(Wall, new EntityCoordinates(grid, 4.5f, 1.5f));
            entMan.SpawnEntity(Wall, new EntityCoordinates(grid, 4.5f, 2.5f));

            for (var y = 1; y <= 3; y++)
            {
                water.SetDepth(grid, new Vector2i(1, y), 7);
                water.SetDepth(grid, new Vector2i(2, y), 7);
            }
        });

        await server.WaitAssertion(() =>
        {
            Settle(water);

            Assert.That(water.GetTotalMass(grid), Is.EqualTo(6f).Within(0.01f));
            var behindWall = water.GetMass(grid, new Vector2i(6, 1));
            var start = water.GetMass(grid, new Vector2i(1, 1));
            Assert.That(behindWall, Is.GreaterThan(0.2f), "Water didn't flow around the wall");
            Assert.That(start - behindWall, Is.LessThan(0.03f), "Water on both sides of the wall didn't level out");
        });

        await ResetFlow(server);
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// A wall between two rooms keeps all the water in the first one.
    /// </summary>
    [Test]
    public async Task WallHoldsWaterBack()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var water = entMan.System<CEWaterSystem>();
        var map = await pair.CreateTestMap();
        var grid = map.Grid.Owner;

        await server.WaitPost(() =>
        {
            DisableFlow(server.CfgMan);
            BuildRoom(entMan, (grid, map.Grid.Comp), new Box2i(0, 0, 8, 2));
            entMan.SpawnEntity(Wall, new EntityCoordinates(grid, 4.5f, 1.5f));

            for (var x = 1; x <= 3; x++)
            {
                water.SetDepth(grid, new Vector2i(x, 1), 5);
            }
        });

        await server.WaitAssertion(() =>
        {
            Settle(water);

            Assert.That(water.GetTotalMass(grid), Is.EqualTo(15f / 7f).Within(0.01f));
            for (var x = 5; x <= 7; x++)
            {
                Assert.That(water.GetMass(grid, new Vector2i(x, 1)), Is.Zero, $"Water got past the wall to {x},1");
            }
        });

        await ResetFlow(server);
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// A wall built over water pushes the water out instead of trapping it.
    /// </summary>
    [Test]
    public async Task WallPushesWaterOut()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var water = entMan.System<CEWaterSystem>();
        var map = await pair.CreateTestMap();
        var grid = map.Grid.Owner;
        var tile = new Vector2i(3, 1);

        await server.WaitPost(() =>
        {
            DisableFlow(server.CfgMan);
            BuildRoom(entMan, (grid, map.Grid.Comp), new Box2i(0, 0, 6, 2));
            water.SetDepth(grid, tile, 7);
        });

        await server.WaitPost(() => entMan.SpawnEntity(Wall, new EntityCoordinates(grid, tile.X + 0.5f, tile.Y + 0.5f)));

        await server.WaitAssertion(() =>
        {
            Settle(water);

            Assert.That(water.GetMass(grid, tile), Is.Zero, "Water stayed inside the wall");
            Assert.That(water.GetTotalMass(grid), Is.EqualTo(1f).Within(0.01f), "Water pushed out of the wall got lost");
        });

        await ResetFlow(server);
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Water over a hole falls to the z-level below.
    /// </summary>
    [Test]
    public async Task WaterFallsThroughHole()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var water = entMan.System<CEWaterSystem>();

        Entity<MapGridComponent> upper = default;
        Entity<MapGridComponent> lower = default;
        var hole = new Vector2i(2, 1);

        await server.WaitPost(() =>
        {
            DisableFlow(server.CfgMan);
            var levels = CreateZLevels(entMan, 2);
            upper = levels[0];
            lower = levels[1];

            BuildRoom(entMan, lower, new Box2i(1, 0, 3, 2));
            FillTiles(entMan, upper, new Box2i(0, 0, 4, 2));
            RemoveTile(entMan, upper, hole);

            water.SetDepth(upper, hole, 5);
        });

        await server.WaitAssertion(() =>
        {
            Settle(water);

            Assert.That(water.GetMass(upper, hole), Is.Zero, "Water stayed over the hole");
            Assert.That(water.GetDepth(lower, hole), Is.EqualTo(5), "Water didn't land on the level below");
        });

        await ResetFlow(server);
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Water pouring steadily through a hole makes a waterfall where it lands on the level below, and the waterfall
    /// dies away once no more water falls.
    /// </summary>
    [Test]
    public async Task PouringWaterMakesWaterfall()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var water = entMan.System<CEWaterSystem>();

        Entity<MapGridComponent> upper = default;
        Entity<MapGridComponent> lower = default;
        var source = new Vector2i(1, 1);
        var hole = new Vector2i(3, 1);

        await server.WaitPost(() =>
        {
            DisableFlow(server.CfgMan);
            var levels = CreateZLevels(entMan, 2);
            upper = levels[0];
            lower = levels[1];

            // A spring at one end of a corridor, a hole at the other, a big room below to catch the water.
            BuildRoom(entMan, upper, new Box2i(0, 0, 4, 2));
            RemoveTile(entMan, upper, hole);
            BuildRoom(entMan, lower, new Box2i(-2, -4, 8, 6));

            water.SetSource(upper, source, 1f);
        });

        await server.WaitAssertion(() =>
        {
            for (var step = 0; step < 60; step++)
            {
                water.SimulateStep();
            }

            Assert.That(water.TryGetFall(lower, hole, out var rate), "No waterfall where the water lands");
            Assert.That(rate, Is.GreaterThan(0.5f), "The waterfall is weaker than the water pouring in");
            Assert.That(water.TryGetFall(upper, hole, out _), Is.False, "The waterfall is on the level the water falls from");
            Assert.That(water.TryGetFall(lower, hole + new Vector2i(1, 0), out _), Is.False, "Water falls where there is no hole");
        });

        // The spring dries up: the last of the water drains away and the fall stops.
        await server.WaitPost(() => water.SetSource(upper, source, null));

        await server.WaitAssertion(() =>
        {
            Settle(water);

            // Falls die away over a few steps of their own.
            for (var step = 0; step < 30; step++)
            {
                water.SimulateStep();
            }

            Assert.That(water.TryGetFall(lower, hole, out _), Is.False, "The waterfall goes on with no water falling");
        });

        await ResetFlow(server);
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// A shallow brook on a hilltop keeps to its bed: the dry ground beside it stays dry, and its water pours only over
    /// the edge of the hill. Falling into the river below, it goes straight on into it: the ground level in between
    /// shows the waterfall but holds no water, and none piles up over the river to spill onto its banks.
    /// </summary>
    [Test]
    public async Task BrookFallsIntoRiver()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var water = entMan.System<CEWaterSystem>();

        Entity<MapGridComponent> hill = default;
        Entity<MapGridComponent> ground = default;
        Entity<MapGridComponent> bed = default;
        var lip = new Vector2i(4, 2);
        var foot = new Vector2i(5, 2);
        const float brook = 3f / 7f;

        await server.WaitPost(() =>
        {
            DisableFlow(server.CfgMan);
            var levels = CreateZLevels(entMan, 3);
            hill = levels[0];
            ground = levels[1];
            bed = levels[2];

            // A hilltop ending at x = 4 above open ground; a river cut through the ground right below the edge.
            FillTiles(entMan, hill, new Box2i(0, 0, 4, 4));
            FillTiles(entMan, ground, new Box2i(0, 0, 8, 4));
            RemoveTile(entMan, ground, foot);
            BuildRoom(entMan, bed, new Box2i(4, 1, 6, 3));

            water.SetRiver(bed, foot, CEWaterSystem.MaxMass, new Vector2(0f, 1f));
            for (var x = 1; x <= lip.X; x++)
            {
                water.SetRiver(hill, new Vector2i(x, 2), brook, new Vector2(1.5f, 0f));
            }
        });

        await server.WaitAssertion(() =>
        {
            for (var step = 0; step < 200; step++)
            {
                water.SimulateStep();
            }

            Assert.That(water.GetMass(hill, new Vector2i(2, 1)), Is.Zero, "The brook spills onto the dry ground beside it");
            Assert.That(water.GetMass(hill, new Vector2i(2, 3)), Is.Zero, "The brook spills onto the dry ground beside it");
            Assert.That(water.GetMass(hill, new Vector2i(0, 2)), Is.Zero, "The brook runs back up from its spring");
            Assert.That(water.GetTotalMass(hill), Is.EqualTo(brook * lip.X).Within(0.2f), "Water gathers on the hill");

            Assert.That(water.TryGetFall(ground, foot, out var rate), "No waterfall over the river");
            Assert.That(rate, Is.GreaterThan(0.5f), "The waterfall is too thin");
            Assert.That(water.GetTotalMass(ground), Is.Zero, "Falling water stays on the ground level or spills onto it");
            Assert.That(water.GetMass(bed, foot), Is.EqualTo(CEWaterSystem.MaxMass), "The river doesn't stay full");
        });

        // The waterfall never stops: the next test on this server would never see its water come to rest.
        await server.WaitPost(() =>
        {
            entMan.DeleteEntity(hill);
            entMan.DeleteEntity(ground);
            entMan.DeleteEntity(bed);
        });

        await ResetFlow(server);
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// More water than a closed pool holds rises through the hole above it onto the next z-level.
    /// </summary>
    [Test]
    public async Task OverfullWaterRisesToLevelAbove()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var water = entMan.System<CEWaterSystem>();

        Entity<MapGridComponent> upper = default;
        Entity<MapGridComponent> lower = default;
        var pool = new Vector2i(2, 1);

        await server.WaitPost(() =>
        {
            DisableFlow(server.CfgMan);
            var levels = CreateZLevels(entMan, 2);
            upper = levels[0];
            lower = levels[1];

            BuildRoom(entMan, lower, new Box2i(1, 0, 3, 2));
            BuildRoom(entMan, upper, new Box2i(1, 0, 3, 2));
            RemoveTile(entMan, upper, pool);

            water.SetMass(lower, pool, 1f);
            water.SetMass(upper, pool, 0.5f);
        });

        await server.WaitAssertion(() =>
        {
            Settle(water);

            Assert.That(water.GetDepth(lower, pool), Is.EqualTo(7), "The pool below isn't full");
            Assert.That(water.GetMass(upper, pool), Is.GreaterThan(0.4f), "Water didn't stay up on the level above the full pool");
            Assert.That(water.GetMass(lower, pool) + water.GetMass(upper, pool), Is.EqualTo(1.5f).Within(0.01f));
        });

        await ResetFlow(server);
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Water poured into a full shaft pushes through the full channel below and rises in the other shaft,
    /// like in connected vessels, until both shafts are level.
    /// </summary>
    [Test]
    public async Task PressureFillsConnectedShaft()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var water = entMan.System<CEWaterSystem>();

        Entity<MapGridComponent> top = default;
        Entity<MapGridComponent> middle = default;
        Entity<MapGridComponent> bottom = default;
        var shaftA = new Vector2i(1, 1);
        var shaftB = new Vector2i(5, 1);

        await server.WaitPost(() =>
        {
            DisableFlow(server.CfgMan);
            var levels = CreateZLevels(entMan, 3);
            top = levels[0];
            middle = levels[1];
            bottom = levels[2];

            // Bottom: a closed channel joining the two shafts, full of water.
            BuildRoom(entMan, bottom, new Box2i(0, 0, 6, 2));
            for (var x = 1; x <= 5; x++)
            {
                water.SetDepth(bottom, new Vector2i(x, 1), 7);
            }

            // Middle: solid floor with two walled shafts going down into the channel. Shaft A is full, shaft B is empty.
            FillTiles(entMan, middle, new Box2i(0, 0, 6, 2));
            BuildRoom(entMan, middle, new Box2i(0, 0, 2, 2));
            BuildRoom(entMan, middle, new Box2i(4, 0, 6, 2));
            RemoveTile(entMan, middle, shaftA);
            RemoveTile(entMan, middle, shaftB);
            water.SetDepth(middle, shaftA, 7);

            // Top: water poured into shaft A, walled in.
            FillTiles(entMan, top, new Box2i(0, 0, 6, 2));
            BuildRoom(entMan, top, new Box2i(0, 0, 2, 2));
            RemoveTile(entMan, top, shaftA);
            water.SetDepth(top, shaftA, 7);
        });

        await server.WaitAssertion(() =>
        {
            var total = water.GetTotalMass(top) + water.GetTotalMass(middle) + water.GetTotalMass(bottom);

            Settle(water);

            Assert.That(water.GetMass(top, shaftA), Is.LessThan(0.05f), "Poured water stayed on top of the full shaft");
            Assert.That(water.GetDepth(middle, shaftB), Is.GreaterThanOrEqualTo(6), "Pressure didn't push the water up the other shaft");
            Assert.That(water.GetMass(top, shaftB), Is.Zero, "Water rose above the level of the poured water");
            Assert.That(water.GetTotalMass(top) + water.GetTotalMass(middle) + water.GetTotalMass(bottom), Is.EqualTo(total).Within(0.02f),
                "Water appeared or vanished under pressure");
        });

        await ResetFlow(server);
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Runs simulation steps until every tile is asleep.
    /// </summary>
    internal static void Settle(CEWaterSystem water)
    {
        for (var step = 0; step < MaxSteps; step++)
        {
            water.SimulateStep();
            if (water.GetActiveTileCount() == 0)
                return;
        }

        Assert.Fail($"Water didn't settle in {MaxSteps} steps");
    }

    /// <summary>
    /// The tests step the simulation themselves.
    /// </summary>
    internal static void DisableFlow(IConfigurationManager config)
    {
        config.SetCVar(CCVars.CEWaterEnabled, false);
    }

    internal static async Task ResetFlow(RobustIntegrationTest.ServerIntegrationInstance server)
    {
        await server.WaitPost(() => server.CfgMan.SetCVar(CCVars.CEWaterEnabled, true));
    }

    /// <summary>
    /// Stacked planet maps joined into a z-network, from the top level (depth 0) down.
    /// </summary>
    internal static List<Entity<MapGridComponent>> CreateZLevels(IEntityManager entMan, int count)
    {
        var mapSystem = entMan.System<SharedMapSystem>();
        var zLevels = entMan.System<CEZLevelsSystem>();

        var levels = new List<Entity<MapGridComponent>>();
        var depths = new Dictionary<EntityUid, int>();
        for (var i = 0; i < count; i++)
        {
            var mapUid = mapSystem.CreateMap(out _);
            var gridComp = entMan.AddComponent<MapGridComponent>(mapUid);
            levels.Add((mapUid, gridComp));
            depths[mapUid] = -i;
        }

        Assert.That(zLevels.TryAddMapsIntoNetwork(zLevels.CreateMapNetwork(), depths));
        return levels;
    }

    /// <summary>
    /// Floor over the whole box, walls along its border.
    /// </summary>
    internal static void BuildRoom(IEntityManager entMan, Entity<MapGridComponent> grid, Box2i box)
    {
        FillTiles(entMan, grid, box);

        for (var x = box.Left; x <= box.Right; x++)
        {
            for (var y = box.Bottom; y <= box.Top; y++)
            {
                if (x == box.Left || x == box.Right || y == box.Bottom || y == box.Top)
                    entMan.SpawnEntity(Wall, new EntityCoordinates(grid, x + 0.5f, y + 0.5f));
            }
        }
    }

    internal static void FillTiles(IEntityManager entMan, Entity<MapGridComponent> grid, Box2i box)
    {
        var mapSystem = entMan.System<SharedMapSystem>();
        var plating = new Tile(IoCManager.Resolve<ITileDefinitionManager>()[Plating].TileId);

        for (var x = box.Left; x <= box.Right; x++)
        {
            for (var y = box.Bottom; y <= box.Top; y++)
            {
                mapSystem.SetTile(grid.Owner, grid.Comp, new Vector2i(x, y), plating);
            }
        }
    }

    internal static void RemoveTile(IEntityManager entMan, Entity<MapGridComponent> grid, Vector2i tile)
    {
        entMan.System<SharedMapSystem>().SetTile(grid.Owner, grid.Comp, tile, Tile.Empty);
    }
}
