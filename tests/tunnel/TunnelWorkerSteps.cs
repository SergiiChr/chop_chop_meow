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
