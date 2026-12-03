#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.Server._CE.Water;
using Content.Server.GameTicking;
using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared.CCVar;
using Content.Shared.Maps;
using Robust.Shared.EntitySerialization;
using Robust.Shared.GameObjects;
using Robust.Shared.IoC;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._CE;

[TestFixture]
public sealed class CEOceanGenerationTest
{
    /// <summary>
    /// Pharus generates its sea: endless water on levels -2 and -1 around the island, closed in so none of it drains
    /// away. A leak would keep flowing forever, so the water must come fully to rest.
    /// </summary>
    [Test]
    public async Task PharusSeaComesToRest()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var entMan = server.EntMan;
        var water = entMan.System<CEWaterSystem>();
        var ticker = entMan.System<GameTicker>();
        var protoManager = server.ResolveDependency<IPrototypeManager>();

        await server.WaitPost(() =>
        {
            server.CfgMan.SetCVar(CCVars.GridFill, false);
            CEWaterTest.DisableFlow(server.CfgMan);
            var opts = DeserializationOptions.Default with { InitializeMaps = true };
            ticker.LoadGameMap(protoManager.Index<GameMapPrototype>("Pharus"), out _, opts);
        });

        await server.WaitAssertion(() =>
        {
            var seaLevels = entMan.AllEntities<CEZMapComponent>()
                .Where(map => map.Comp.Depth is -2 or -1)
                .ToList();

            Assert.That(seaLevels, Has.Count.EqualTo(2), "Pharus has no levels -2 and -1");
            foreach (var level in seaLevels)
            {
                Assert.That(water.GetSourceCount(level), Is.GreaterThan(10000), $"No sea on level {level.Comp.Depth}");
            }

            // Nothing but the sea outside the city: open water just beyond the city on every side.
            var surface = seaLevels.First(level => level.Comp.Depth == -1);
            var city = GetCityBounds(entMan, entMan.AllEntities<CEZMapComponent>().Select(map => map.Owner));
            TestContext.Out.WriteLine($"City bounds: {city}");

            var center = city.Center;
            var probes = new[]
            {
                new Vector2i(city.Left - 4, (int) center.Y),
                new Vector2i(city.Right + 4, (int) center.Y),
                new Vector2i((int) center.X, city.Bottom - 4),
                new Vector2i((int) center.X, city.Top + 4),
            };

            foreach (var probe in probes)
            {
                Assert.That(water.IsSource(surface, probe), $"No sea at {probe}, just outside the city");
                Assert.That(water.GetDepth(surface, probe), Is.EqualTo(7), $"Sea at {probe} isn't deep");
            }

            var totalBefore = seaLevels.Sum(level => water.GetTotalMass(level));
            CEWaterTest.Settle(water);
            var totalAfter = seaLevels.Sum(level => water.GetTotalMass(level));

            Assert.That(water.GetActiveTileCount(), Is.Zero, "The sea never came to rest: water leaks somewhere");
            Assert.That(totalAfter, Is.EqualTo(totalBefore).Within(totalBefore * 0.02f), "The sea lost or gained a lot of water");
        });

        await CEWaterTest.ResetFlow(server);
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Bounding box of the mapped tiles of every level, before the sea was added: tiles that aren't sand.
    /// </summary>
    private static Box2i GetCityBounds(IEntityManager entMan, IEnumerable<EntityUid> levels)
    {
        var mapSystem = entMan.System<SharedMapSystem>();
        var tileMan = IoCManager.Resolve<ITileDefinitionManager>();
        var sand = tileMan["CESand"].TileId;

        var min = new Vector2i(int.MaxValue, int.MaxValue);
        var max = new Vector2i(int.MinValue, int.MinValue);
        foreach (var level in levels)
        {
            if (!entMan.TryGetComponent<MapGridComponent>(level, out var grid))
                continue;

            var tiles = mapSystem.GetAllTilesEnumerator(level, grid);
            while (tiles.MoveNext(out var tileRef))
            {
                if (tileRef.Value.Tile.TypeId == sand)
                    continue;

                min = Vector2i.ComponentMin(min, tileRef.Value.GridIndices);
                max = Vector2i.ComponentMax(max, tileRef.Value.GridIndices);
            }
        }

        return new Box2i(min, max);
    }
}
