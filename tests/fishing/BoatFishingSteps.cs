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

    /// <summary>Gets the yard's only net set at sea and waits for the worker to step back onto the Pier.</summary>
    internal static FishNet SetWorkerNet(World world, Worker worker, Thing boat) {
        world.SetDuty(worker, boat, JobKind.NetFishing, true);
        SafeTick(world, 60, .05f, until: () => world.FishNets.Deployed.Count == 1 && worker.FishingTrip == null);
        Require(world.FishNets.Deployed.Count == 1 && worker.FishingTrip == null && boat.Boat?.FishingNet == world.FishNets.Deployed[0].Id,
            $"the worker should return after setting the yard's net, status {worker.Status}");
        return world.FishNets.Deployed[0];
    }

    /// <summary>Leaves a player-set net at a school that a wader scattered before the worker takes over.</summary>
    internal static (FishNet Net, PlayerState Wader) LeaveNetAtScatteredSchool(World world, Thing pier, Thing rack) {
        Require(world.Transfer(rack.Inventory, world.Backpack, FishNets.Item, 1) == 1, "the player should take the yard's only net");
        var playerBoat = world.Boats.PlaceDocked(pier, 0);
        world.Player = world.Boats.LandingPoint(playerBoat)!.Value;
        world.SelectInHand(FishNets.Item);
        FishNetSteps.Board(world, playerBoat);
        HoldTide(world, 1);
        var coastal = Terrain.Point(Terrain.Waterline(-12) + 3.7f, -12);
        FishNetSteps.SkipVoyage(world, playerBoat, coastal + Terrain.Seaward * 2);
        Require(world.FishNets.Set(coastal), "the player should be able to leave a net at the coastal school");
        var net = world.FishNets.Deployed[0];
        var wader = world.Arrive("wader", 2);
        wader.Pos = WadingSteps.LowTideEdge(-12);
        world.Tick(.1f);
        Require(world.FishSchools.SchoolAt(FishingWater.Sea, coastal) == null, "wading should scatter the school from the deployed net");
        wader.Pos = PierSite.Approach(pier);
        return (net, wader);
    }
}
