using ChopChopMeow;
using Godot;
using static Checks;
using static WorldSteps;
using static SteelPipeSteps;
using static PlumbingSteps;
using static SetupSteps;

internal static class TunnelWorkerSteps {
    internal static (World World, Thing Site) Marked(GameData data) {
        var world = FundedWorld(data);
        world.Player = BadlandsTerrain.Point(0, 2);
        world.Look();
        world.Player = TunnelProject.Marker;
        var site = world.Construction.Build(ThingKind.Tunnel, world.Player);
        Require(site != null, "the player can mark the tunnel after visiting the Badlands");
        return (world, site!);
    }

    internal static Thing WaterLine(World world, Thing site) {
        var socket = Terrain.TileAt(site.Pos);
        var source = socket + Vector2I.Left;
        var barrel = world.Add(ThingKind.Barrel, source);
        InstallPlumbing(world, barrel);
        InstallPlumbing(world, site);
        LayPipe(world, source);
        LayPipe(world, socket);
        barrel.Inventory.Add(Water.Liquid, 40);
        return barrel;
    }

    /// <summary>Places the pump in the lake's northern shallows and lays a connected pipe to the valley tunnel.</summary>
    internal static Thing ConnectLakePump(World world, Thing site) {
        var bank = Terrain.WaterPoint(Terrain.Lake + Vector2.Up * 25);
        var intake = Terrain.TileAt(bank + Vector2.Down * 1.1f);
        world.Player = (Vector2)intake + Vector2.Up * 3;
        Give(world, world.Data.Buildings[ThingKind.Pump].Cost);
        var pump = world.Construction.Build(ThingKind.Pump, intake);
        Require(pump != null, "the lake intake must allow a pump with its handle on dry ground");
        var socket = Terrain.TileAt(site.Pos);
        for (int x = intake.X; x > socket.X; x--) LayPipe(world, new Vector2I(x, intake.Y));
        LayPipe(world, new Vector2I(socket.X, intake.Y), shape: PipeShape.Cross);
        for (int y = intake.Y - 1; y >= socket.Y; y--) LayPipe(world, new Vector2I(socket.X, y), Mathf.Pi / 2);
        InstallPlumbing(world, site);
        return pump;
    }

    /// <summary>Starts a quarter-second before a rubble load so the check can focus on where the worker carries it.</summary>
    internal static Worker CollectRubble(World world, Thing site) {
        site.TunnelStage = TunnelStage.ClearRubble;
        site.TunnelBlasts = world.Tunnel.SpotCount;
        site.Progress = world.Data.HourSeconds - .25f;
        var worker = AddWorker(world, site.Pos);
        worker.Tool = "steel_shovel";
        world.SetDuty(worker, site, JobKind.TunnelWork, true);
        Work(world, 60, () => worker.Bag["stone"] > 0);
        Require(worker.Bag["stone"] == 12, $"the shovel worker must collect one full load: {worker.Status}");
        return worker;
    }
}
