using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

internal static class BoatFishingSteps {
    /// <summary>Stocks one net in a seaside tool rack with room for catches in storage.</summary>
    internal static (World World, Thing Pier, Thing Boat, Thing Rack, Thing Chest, Worker Worker) FishingYard(GameData data) {
        var world = EmptyWorld(data);
        var (pier, boat, rack, chest, worker) = StockFishingYard(world);
        return (world, pier, boat, rack, chest, worker);
    }

    internal static (Thing Pier, Thing Boat, Thing Rack, Thing Chest, Worker Worker) StockFishingYard(World world) {
        var pier = PlaceFinishedPier(world);
        var boat = FishNetSteps.DockBoat(world, pier);
        var rack = world.Add(ThingKind.Toolstation, PierSite.Approach(pier) + Terrain.Sideways * 3);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, PierSite.Approach(pier) - Terrain.Seaward * 5 - Terrain.Sideways * 3));
        var worker = AddWorker(world, PierSite.Approach(pier));
        Give(world, FishNets.Item);
        world.Player = rack.Pos + Vector2.One;
        Require(world.Transfer(world.Backpack, rack.Inventory, FishNets.Item, 1) == 1, "the rack should hold one net");
        return (pier, boat, rack, chest, worker);
    }
}
