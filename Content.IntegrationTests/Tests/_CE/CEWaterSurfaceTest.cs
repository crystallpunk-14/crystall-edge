#nullable enable
using System.Numerics;
using Content.Client._CE.Water;
using Content.Server._CE.Water;
using Robust.Shared.GameObjects;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._CE;

[TestFixture]
public sealed class CEWaterSurfaceTest
{
    /// <summary>
    /// Open tiles over water filled to the top show its surface on the level above: a big body of water is sea,
    /// a small one is a lake.
    /// </summary>
    [Test]
    public async Task SurfaceShowsSeaAndLake()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var server = pair.Server;
        var client = pair.Client;
        var entMan = server.EntMan;
        var water = entMan.System<CEWaterSystem>();

        Entity<MapGridComponent> upper = default;
        var seaTile = new Vector2i(10, 10);
        var lakeTile = new Vector2i(41, 11);
        var floorTile = new Vector2i(10, 30);

        await server.WaitPost(() =>
        {
            CEWaterTest.DisableFlow(server.CfgMan);
            var levels = CEWaterTest.CreateZLevels(entMan, 2);
            upper = levels[0];
            var lower = levels[1];

            // Below: a 21x21 pool (sea) and a 3x3 pool (lake). Above: open over both, with some floor elsewhere.
            CEWaterTest.BuildRoom(entMan, lower, new Box2i(-1, -1, 21, 21));
            CEWaterTest.BuildRoom(entMan, lower, new Box2i(39, 9, 43, 13));
            CEWaterTest.FillTiles(entMan, upper, new Box2i(0, 30, 20, 31));

            for (var x = 0; x <= 20; x++)
            {
                for (var y = 0; y <= 20; y++)
                {
                    water.SetDepth(lower, new Vector2i(x, y), 7);
                }
            }

            for (var x = 40; x <= 42; x++)
            {
                for (var y = 10; y <= 12; y++)
                {
                    water.SetDepth(lower, new Vector2i(x, y), 7);
                }
            }
        });

        var seen = false;
        var sea = false;
        var lakeSea = true;
        var floorSurface = true;

        // The client gets the water a moment later and rebuilds surfaces once a second.
        for (var attempt = 0; attempt < 50 && !seen; attempt++)
        {
            await pair.RunTicksSync(10);
            await Task.Delay(100);

            await client.WaitPost(() =>
            {
                var surfaces = client.EntMan.System<CEWaterSurfaceSystem>();
                var clientUpper = client.EntMan.GetEntity(server.EntMan.GetNetEntity(upper.Owner));
                seen = surfaces.TryGetSurface(clientUpper, seaTile, out sea)
                       && surfaces.TryGetSurface(clientUpper, lakeTile, out lakeSea);
                floorSurface = surfaces.TryGetSurface(clientUpper, floorTile, out _);
            });
        }

        Assert.That(seen, "The client shows no water surface over full water");
        Assert.That(sea, "A 21x21 body of water isn't sea");
        Assert.That(lakeSea, Is.False, "A 3x3 body of water isn't a lake");
        Assert.That(floorSurface, Is.False, "A water surface shows on a floor tile");

        await CEWaterTest.ResetFlow(server);
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// A river looks like a lake even where it runs through the sea, and the client knows its current.
    /// </summary>
    [Test]
    public async Task RiverLooksLikeLake()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var server = pair.Server;
        var client = pair.Client;
        var entMan = server.EntMan;
        var water = entMan.System<CEWaterSystem>();

        Entity<MapGridComponent> upper = default;
        Entity<MapGridComponent> lower = default;
        var seaTile = new Vector2i(10, 10);
        var riverTile = new Vector2i(10, 0);

        await server.WaitPost(() =>
        {
            CEWaterTest.DisableFlow(server.CfgMan);
            var levels = CEWaterTest.CreateZLevels(entMan, 2);
            upper = levels[0];
            lower = levels[1];

            // A 21x21 pool whose bottom row is a river running east.
            CEWaterTest.BuildRoom(entMan, lower, new Box2i(-1, -1, 21, 21));
            for (var x = 0; x <= 20; x++)
            {
                for (var y = 0; y <= 20; y++)
                {
                    if (y == 0)
                        water.SetRiver(lower, new Vector2i(x, y), CEWaterSystem.MaxMass, new Vector2(1.5f, 0f));
                    else
                        water.SetDepth(lower, new Vector2i(x, y), 7);
                }
            }
        });

        var seen = false;
        var sea = false;
        var riverSea = true;
        var riverCurrent = Vector2.Zero;

        for (var attempt = 0; attempt < 50 && !seen; attempt++)
        {
            await pair.RunTicksSync(10);
            await Task.Delay(100);

            await client.WaitPost(() =>
            {
                var surfaces = client.EntMan.System<CEWaterSurfaceSystem>();
                var clientWater = client.EntMan.System<CEClientWaterSystem>();
                var clientUpper = client.EntMan.GetEntity(server.EntMan.GetNetEntity(upper.Owner));
                var clientLower = client.EntMan.GetEntity(server.EntMan.GetNetEntity(lower.Owner));
                seen = surfaces.TryGetSurface(clientUpper, seaTile, out sea)
                       && surfaces.TryGetSurface(clientUpper, riverTile, out riverSea);
                clientWater.TryGetCurrent(clientLower, riverTile, out riverCurrent, out _);
            });
        }

        Assert.That(seen, "The client shows no water surface over the river and the sea");
        Assert.That(sea, "The 21x20 body of water next to the river isn't sea");
        Assert.That(riverSea, Is.False, "The river looks like the sea");
        Assert.That(riverCurrent.X, Is.EqualTo(1.5f).Within(0.05f), "The client doesn't know the river's current");

        await CEWaterTest.ResetFlow(server);
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// A column of full water over two levels shows its surface once, on top: not on the middle level, which holds
    /// water of its own.
    /// </summary>
    [Test]
    public async Task ColumnShowsSurfaceOnlyOnTop()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var server = pair.Server;
        var client = pair.Client;
        var entMan = server.EntMan;
        var water = entMan.System<CEWaterSystem>();

        Entity<MapGridComponent> top = default;
        Entity<MapGridComponent> middle = default;
        var tile = new Vector2i(2, 2);

        await server.WaitPost(() =>
        {
            CEWaterTest.DisableFlow(server.CfgMan);
            var levels = CEWaterTest.CreateZLevels(entMan, 3);
            top = levels[0];
            middle = levels[1];
            var bottom = levels[2];

            CEWaterTest.BuildRoom(entMan, bottom, new Box2i(0, 0, 4, 4));
            CEWaterTest.BuildRoom(entMan, middle, new Box2i(0, 0, 4, 4));
            for (var x = 1; x <= 3; x++)
            {
                for (var y = 1; y <= 3; y++)
                {
                    var inside = new Vector2i(x, y);
                    CEWaterTest.RemoveTile(entMan, middle, inside);
                    water.SetDepth(bottom, inside, 7);
                    water.SetDepth(middle, inside, 7);
                }
            }
        });

        var onTop = false;
        var onMiddle = true;
        for (var attempt = 0; attempt < 50 && !onTop; attempt++)
        {
            await pair.RunTicksSync(10);
            await Task.Delay(100);

            await client.WaitPost(() =>
            {
                var surfaces = client.EntMan.System<CEWaterSurfaceSystem>();
                onTop = surfaces.TryGetSurface(client.EntMan.GetEntity(server.EntMan.GetNetEntity(top.Owner)), tile, out _);
                onMiddle = surfaces.TryGetSurface(client.EntMan.GetEntity(server.EntMan.GetNetEntity(middle.Owner)), tile, out _);
            });
        }

        Assert.That(onTop, "No surface on top of the column");
        Assert.That(onMiddle, Is.False, "A second surface shows inside the column");

        await CEWaterTest.ResetFlow(server);
        await pair.CleanReturnAsync();
    }
}
