using System.Linq;
using ChopChopMeow;
using static Checks;
using static WorldSteps;
using static BoatFishingSteps;

internal static class BoatFishingChecks {
    internal static void Run(GameData data) {
        Test(CheckAssignedWorkerBringsARealNetCatchToStorage, data);
        Test(CheckWorkerBringsBackAFullNetAfterTheSchoolMoves, data);
        Test(CheckPlayerAndWorkersWaitForTheOccupiedBoatAndRemovalReturnsItAfterReload, data);
    }

    private static void CheckWorkerBringsBackAFullNetAfterTheSchoolMoves(GameData data) {
        var (world, pier, boat, rack, _, worker) = FishingYard(data);
        var (net, wader) = LeaveNetAtScatteredSchool(world, pier, rack);
        world.As(wader, () => world.SetDuty(worker, boat, JobKind.NetFishing, true));
        SafeTick(world, 140, .05f, until: () => worker.FishingTrip == null && worker.Bag[FishingRod.RawFish] == 4);
        Require(world.FishSchools.SchoolAt(FishingWater.Sea, net.Position) == null &&
            world.FishNets.Deployed.Count == 0 && worker.FishingTrip == null && worker.Bag[FishingRod.RawFish] == 4,
            $"the worker should bring this full net and catch ashore after the school has left, status {worker.Status}");
    }

    private static void CheckAssignedWorkerBringsARealNetCatchToStorage(GameData data) {
        var (world, pier, boat, rack, chest, worker) = FishingYard(data);
        world.Boats.PlaceDocked(pier, 0);
        world.Boats.PlaceDocked(pier, 1);
        Require(JobKinds.TryParse("net_fishing", out var job) && world.Jobs(boat).Contains(job),
            "a boat should offer the Net fishing job");
        world.SetDuty(worker, boat, job, true);
        Require(World.HasDuty(worker, boat.Id, job), "the worker should receive the boat job");
        int trips = 0;
        bool sawNet = false, hadCatchAboard = false, backAfterSetting = false;
        for (int i = 0; i < 3000 && chest.Inventory[FishingRod.RawFish] < 4; i++) {
            world.Tick(.05f);
            Require(!OffshoreWater.IsDangerous(boat.Pos, BoatHullPlan.RoughWaterLimit), "the boat must stay inside its safe range");
            sawNet |= world.FishNets.Deployed.Count > 0;
            if (sawNet && boat.Boat!.PierId == pier.Id) backAfterSetting = true;
            if (!hadCatchAboard && worker.Bag[FishingRod.RawFish] > 0 && boat.Boat!.PierId == 0) {
                hadCatchAboard = true;
                world.Deserialize(world.Serialize());
                boat = world.Find(boat.Id)!;
                chest = world.Find(chest.Id)!;
                rack = world.Find(rack.Id)!;
                worker = world.Workers[0];
                Require(worker.Bag[FishingRod.RawFish] == 4 && worker.Tool == FishNets.Item && world.FishNets.Deployed.Count == 0,
                    "a save on the way home should restore the lifted net and the whole catch aboard the boat");
            }
            trips = boat.Rounds;
        }
        Require(sawNet && backAfterSetting && hadCatchAboard && trips >= 1,
            $"the worker should set the shared net, moor, then lift it aboard and moor again, saw net {sawNet}, returned {backAfterSetting}, catch aboard {hadCatchAboard}, trips {trips}, status {worker.Status}");
        Require(rack.Inventory[FishNets.Item] == 0 && worker.Tool == FishNets.Item && world.FishNets.Deployed.Count == 0,
            "the worker should use the rack's net and bring that net back from the sea");
        Require(chest.Inventory[FishingRod.RawFish] == 4,
            $"the worker should unload four Raw fish in storage, chest has {chest.Inventory[FishingRod.RawFish]}, worker holds {worker.Bag[FishingRod.RawFish]} at {worker.Pos}, chest at {chest.Pos}, status {worker.Status}");
    }

    private static void CheckPlayerAndWorkersWaitForTheOccupiedBoatAndRemovalReturnsItAfterReload(GameData data) {
        var (world, pier, boat, rack, _, worker) = FishingYard(data);
        world.Player = world.Boats.LandingPoint(boat)!.Value;
        world.SetDuty(worker, boat, JobKind.NetFishing, true);
        Require(World.HasDuty(worker, boat.Id, JobKind.NetFishing), "the worker should keep the assignment while the player uses the boat");
        FishNetSteps.Board(world, boat);
        SafeTick(world, 3);
        Require(rack.Inventory[FishNets.Item] == 1 && worker.FishingTrip == null, "an occupied rowboat should not send the worker for its net");
        Require(world.Boats.Leave(), "the player should be able to give up the boat at the Pier");
        SafeTick(world, 30, .05f, until: () => worker.FishingTrip?.Phase == BoatFishingPhase.Boarding);
        Require(worker.FishingTrip?.Phase == BoatFishingPhase.Boarding && !world.Boats.Board(boat),
            "the boarding worker should reserve the boat against a player at the dock");
        SafeTick(world, 4, .05f);
        Require(worker.FishingTrip?.Phase == BoatFishingPhase.Outbound && boat.Boat!.PierId == 0,
            "the worker should row out before the save");
        world.Deserialize(world.Serialize());
        boat = world.Find(boat.Id)!;
        worker = world.Workers[0];
        Require(worker.FishingTrip?.Phase == BoatFishingPhase.Outbound && worker.Tool == FishNets.Item,
            "reloading should put the worker and the same net aboard");
        world.SetDuty(worker, boat, JobKind.NetFishing, false);
        world.Deserialize(world.Serialize());
        boat = world.Find(boat.Id)!;
        worker = world.Workers[0];
        Require(worker.FishingTrip != null && !World.HasDuty(worker, boat.Id, JobKind.NetFishing),
            "saving after cancellation should keep the return trip without restoring the duty");
        SafeTick(world, 25, .05f, until: () => worker.FishingTrip == null);
        Require(worker.FishingTrip == null && boat.Boat!.PierId == pier.Id && world.CanStand(worker.Pos),
            "removing the job offshore should send the worker back to a berth and put them safely ashore");
        Require(world.FishNets.Deployed.Count == 0 && worker.Bag[FishingRod.RawFish] == 0,
            "a cancelled outbound trip should leave the sea and the worker's hands empty");
    }
}
