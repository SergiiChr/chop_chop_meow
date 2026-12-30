using System.Linq;
using System.Text.Json.Nodes;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

/// <summary>Deterministic ways into the Beehive coke oven's loading job.</summary>
internal static class CokeOvenSteps {
    internal static readonly Vector2 OvenSite = Terrain.Spawn + new Vector2(0, -3);

    internal static Thing Oven(World world, float rotation = 0) {
        LearnOvenPlan(world);
        Give(world, world.Data.Buildings[ThingKind.BeehiveCokeOven].Cost);
        world.Player = OvenSite + new Vector2(2.6f, 1.4f);
        var oven = world.Construction.Build(ThingKind.BeehiveCokeOven, OvenSite, rotation);
        Require(oven != null, "A learned oven plan should place on dry ground with room to use the steps.");
        return oven!;
    }

    internal static void LearnOvenPlan(World world) {
        if (world.Schematics.HasRead(Schematics.MetalworkingBook)) return;
        // The delivery trip is covered by the schematic check. Start the oven checks with the book in hand.
        world.Schematics.ReachTimberLimit();
        Give(world, Schematics.MetalworkingBook);
        TemporarilyDiscover(world, Schematics.MetalworkingBook);
        world.Schematics.Read(Schematics.MetalworkingBook);
        Require(world.Construction.PlanUnavailable(ThingKind.BeehiveCokeOven) == null, "The book should teach the oven plan.");
    }

    internal static void LoadCoal(World world, Thing oven, int count = 4) {
        Give(world, "coal", count);
        Require(world.LoadInput(oven, "coal", count) == count, "A player in reach should be able to leave Coal at the steps.");
    }

    /// <summary>The first oven build saved only the loader's peer ID. Drops the newer player link to exercise that v45 save shape.</summary>
    internal static string SaveWithoutPlayerLoadLink(World world, string key) {
        var save = JsonNode.Parse(world.Serialize())!;
        Require(save["Party"]?[key]?.AsObject().Remove("LoadingCokeOvenId") == true, "The current save should include the loader's oven link.");
        return save.ToJsonString(GameData.Json);
    }

    internal static Worker Loader(World world, Thing oven, WorkerTier tier, bool fall) {
        // Finding the occasional bad draw by operating for hundreds of batches would take hours.
        oven.BatchNumber = Enumerable.Range(0, 5000).First(attempt => BeehiveCokeOven.Falls(oven.Id, attempt) == fall);
        var worker = AddWorker(world, BeehiveCokeOven.Stand(oven) + new Vector2(.8f, .35f), tier);
        world.SetDuty(worker, oven, JobKind.LoadCokeOven, true);
        Require(World.HasDuty(worker, oven.Id, JobKind.LoadCokeOven), "A worker of any tier should be eligible to load the oven.");
        return worker;
    }

    internal static void WaitForLoading(World world, Thing oven) {
        SafeTick(world, 6, until: () => oven.CokeOvenLoading is { Progress: > .1f });
        Require(oven.CokeOvenLoading is { Progress: > .1f }, "The operator should reach the steps and start loading the hatch.");
    }

    internal static void WaitForCoke(World world, Thing oven) {
        SafeTick(world, 30, until: () => oven.Inventory["coke"] > 0);
        Require(oven.Inventory["coke"] == 3, "One loaded batch must finish unattended and leave three Coke.");
    }
}
