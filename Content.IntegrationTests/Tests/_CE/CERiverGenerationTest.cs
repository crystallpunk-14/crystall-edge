#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Server._CE.Procedural.Wildlands.Components;
using Content.Server._CE.Water;
using Content.Server.GameTicking;
using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared.CCVar;
using Content.Shared.Maps;
using Robust.Shared.EntitySerialization;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._CE;

[TestFixture]
public sealed class CERiverGenerationTest
{
    /// <summary>
    /// The Dev map grows wildlands with rivers: flowing endless water on level -1 in channels cut through the ground of
    /// level 0, closed in by banks so none of it drains into the caves. Small tributaries rise as shallow brooks on the
    /// hills of level 1 and fall from a cliff into the head of their river.
    /// </summary>
    [Test]
    [TestCase(1)] // a big river with brooks
    [TestCase(2)] // small rivers flowing together into a big one
    [TestCase(8)] // a big river and a medium one
    public async Task DevRiversFlowAndStayInBed(int seed)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var entMan = server.EntMan;
        var water = entMan.System<CEWaterSystem>();
        var mapSystem = entMan.System<SharedMapSystem>();
        var ticker = entMan.System<GameTicker>();
        var protoManager = server.ResolveDependency<IPrototypeManager>();

        await server.WaitPost(() =>
        {
            server.CfgMan.SetCVar(CCVars.GridFill, false);
            server.CfgMan.SetCVar(CCVars.CEWildlandsSeed, seed);
            CEWaterTest.DisableFlow(server.CfgMan);
            var opts = DeserializationOptions.Default with { InitializeMaps = true };
            ticker.LoadGameMap(protoManager.Index<GameMapPrototype>("Dev"), out _, opts);
        });

        await server.WaitAssertion(() =>
        {
            // The level holding the rivers records them (cewildlands tells which river system came out); other maps
            // left on this server by other tests have z-levels of the same depths.
            var (bed, info) = entMan.AllEntities<CEWildlandsRiversComponent>().Single();
            Assert.That(entMan.GetComponent<CEZMapComponent>(bed).Depth, Is.EqualTo(-1));
            Assert.That(water.TryGetZGrid(bed, 1, out var groundLevel), "No ground above the rivers");
            Assert.That(water.TryGetZGrid(bed, 2, out var hillsLevel), "No hills above the ground");
            var (ground, groundGrid) = groundLevel;
            var (hills, hillsGrid) = hillsLevel;
            var bedGrid = entMan.GetComponent<MapGridComponent>(bed);

            Assert.That(entMan.TryGetComponent<CEWaterGridComponent>(bed, out var bedWater), "No water on level -1");
            var rivers = bedWater!.Rivers;
            TestContext.Out.WriteLine($"Seed {seed}: {rivers.Count} river tiles");
            Assert.That(rivers, Has.Count.GreaterThan(200), "Hardly any river on the Dev map");

            Assert.That(info.Preset, Is.Not.Empty, "The river system has no preset");
            Assert.That(info.WaterTiles, Is.EqualTo(rivers.Count));
            TestContext.Out.WriteLine($"Seed {seed}: {info.Preset}, {info.Tributaries} of {info.PlannedTributaries} " +
                                      $"tributaries, {info.Waterfalls} waterfalls");

            foreach (var (tile, current) in rivers)
            {
                Assert.That(mapSystem.GetTileRef(ground, groundGrid, tile).Tile.IsEmpty,
                    $"River at {tile} is covered by the ground of level 0");
                Assert.That(mapSystem.GetTileRef(bed, bedGrid, tile).Tile.IsEmpty, Is.False,
                    $"River at {tile} has no bed");
                Assert.That(water.GetDepth(bed, tile), Is.EqualTo(7), $"River at {tile} isn't full");
                Assert.That(current.Length(), Is.GreaterThan(0.3f), $"River at {tile} doesn't flow");
            }

            // Banks: every tile beside a river is walled off, and the current never jumps between neighbouring tiles
            // (the water shaders would tear the waves apart along such a jump).
            var sides = new[] { new Vector2i(1, 0), new Vector2i(-1, 0), new Vector2i(0, 1), new Vector2i(0, -1) };
            var maxJump = 0f;
            foreach (var (tile, current) in rivers)
            {
                foreach (var side in sides)
                {
                    var next = tile + side;
                    if (rivers.TryGetValue(next, out var nextCurrent))
                    {
                        var jump = (nextCurrent - current).Length();
                        maxJump = MathF.Max(maxJump, jump);
                        continue;
                    }

                    Assert.That(water.IsBlocked((bed, bedGrid), next), $"River at {tile} has no bank at {next}");
                }
            }

            TestContext.Out.WriteLine($"Seed {seed}: largest current jump {maxJump:0.000}");
            // A tight bend turns the current by about 0.3 tiles per second from tile to tile; a jump where a tributary
            // joins or two parts of a course meet was over 1 before the currents were smoothed.
            Assert.That(maxJump, Is.LessThan(0.45f), "The current jumps between neighbouring river tiles");

            // The main river runs across the island from edge to edge: the water reaches the void at two far-apart
            // places.
            var edges = new List<Vector2i>();
            foreach (var tile in rivers.Keys)
            {
                foreach (var side in sides)
                {
                    var next = tile + side;
                    if (!rivers.ContainsKey(next) && mapSystem.GetTileRef(ground, groundGrid, next).Tile.IsEmpty)
                        edges.Add(tile);
                }
            }

            var farthest = 0f;
            foreach (var a in edges)
            {
                foreach (var b in edges)
                {
                    farthest = MathF.Max(farthest, (a - b).Length);
                }
            }

            Assert.That(farthest, Is.GreaterThan(60f), "The river doesn't run from one edge of the island to another");

            // One river system: every tributary flows into the main river, none stops short of it.
            var start = rivers.Keys.First();
            var connected = new HashSet<Vector2i> { start };
            var frontier = new Queue<Vector2i>();
            frontier.Enqueue(start);
            while (frontier.TryDequeue(out var tile))
            {
                foreach (var side in new[] { new Vector2i(1, 0), new Vector2i(-1, 0), new Vector2i(0, 1), new Vector2i(0, -1) })
                {
                    var next = tile + side;
                    if (rivers.ContainsKey(next) && connected.Add(next))
                        frontier.Enqueue(next);
                }
            }

            Assert.That(connected, Has.Count.EqualTo(rivers.Count), "Some river doesn't flow into the others");

            // Brooks: shallow river water on the hills, which spills nowhere but over the lip of its cliff, right above
            // the river it falls into.
            var brooks = entMan.TryGetComponent<CEWaterGridComponent>(hills, out var hillWater)
                ? hillWater.Rivers
                : new Dictionary<Vector2i, Vector2>();
            TestContext.Out.WriteLine($"Seed {seed}: {brooks.Count} brook tiles");
            Assert.That(brooks, Has.Count.GreaterThanOrEqualTo(info.Waterfalls * 6), "The brooks are too short");
            Assert.That(info.Waterfalls == 0, Is.EqualTo(brooks.Count == 0));

            // The Dev island has hills enough: small rivers rise on them rather than on the plain.
            if (info.Preset != "mainWithMedium" && info.Tributaries > 0)
                Assert.That(info.Waterfalls, Is.GreaterThan(0), "No small river rises on the hills");

            var lips = 0;
            foreach (var (tile, current) in brooks)
            {
                Assert.That(water.GetDepth(hills, tile), Is.EqualTo(3), $"Brook at {tile} isn't shallow");
                Assert.That(current.Length(), Is.GreaterThan(0.3f), $"Brook at {tile} doesn't flow");
                Assert.That(mapSystem.GetTileRef(hills, hillsGrid, tile).Tile.IsEmpty, Is.False,
                    $"Brook at {tile} has no bed");

                foreach (var side in sides)
                {
                    var next = tile + side;
                    if (brooks.ContainsKey(next) || !mapSystem.GetTileRef(hills, hillsGrid, next).Tile.IsEmpty)
                        continue;

                    lips++;
                    Assert.That(rivers.ContainsKey(next), $"Brook at {tile} spills over at {next} where no river is below");
                    Assert.That(Vector2.Dot(current, side), Is.GreaterThan(0f),
                        $"Brook at {tile} doesn't run over the edge at {next}");
                }
            }

            Assert.That(lips, Is.EqualTo(info.Waterfalls), "Every brook falls from one lip");

            var totalBefore = water.GetTotalMass(bed);
            var hillsBefore = water.GetTotalMass(hills);

            // The waterfalls never stop: only they stay awake.
            for (var step = 0; step < 400; step++)
            {
                water.SimulateStep();
            }

            var totalAfter = water.GetTotalMass(bed);
            var active = water.GetActiveTileCount();
            TestContext.Out.WriteLine($"Seed {seed}: {active} tiles still flowing");
            Assert.That(active, Is.LessThanOrEqualTo(info.Waterfalls * 4),
                "The rivers never came to rest: water leaks somewhere");
            Assert.That(totalAfter, Is.EqualTo(totalBefore).Within(totalBefore * 0.02f), "The rivers lost or gained a lot of water");
            Assert.That(water.GetTotalMass(ground), Is.Zero.Within(0.001f), "River water got onto the ground of level 0");

            // The brooks keep to their beds: besides them, only the water falling over the lips is on the hills.
            Assert.That(water.GetTotalMass(hills) - hillsBefore, Is.LessThan(0.2f * info.Waterfalls + 0.001f),
                "A brook floods its hill");

            // Each fall lands in a river.
            var falls = entMan.TryGetComponent<CEWaterGridComponent>(ground, out var groundWater)
                ? groundWater.Falls
                : new Dictionary<Vector2i, float>();
            Assert.That(falls, Has.Count.EqualTo(info.Waterfalls), "Not every brook makes a waterfall");
            foreach (var (tile, rate) in falls)
            {
                TestContext.Out.WriteLine($"Seed {seed}: waterfall at {tile}, {rate:0.00} per second");
                Assert.That(rivers.ContainsKey(tile), $"The waterfall at {tile} doesn't fall into a river");
                Assert.That(water.TryGetFall(ground, tile, out _), Is.True);
            }
        });

        await server.WaitPost(() => server.CfgMan.SetCVar(CCVars.CEWildlandsSeed, 0));
        await CEWaterTest.ResetFlow(server);
        await pair.CleanReturnAsync();
    }
}
