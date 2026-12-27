using System.Linq;
using ChopChopMeow;
using static Checks;
using static WorldSteps;
using static BoatFishingSteps;

internal static class BoatFishingChecks {
    internal static void Run(GameData data) {
        Test(CheckAssignedWorkerBringsARealNetCatchToStorage, data);
        Test(CheckWorkerBoatWaitsForTheSharedNetAnimations, data);
        Test(CheckWorkerBringsBackAFullNetAfterTheSchoolMoves, data);
        Test(CheckPlayerAndWorkersWaitForTheOccupiedBoatAndRemovalReturnsItAfterReload, data);
        Test(CheckPlayerLiftClearsTheWorkerBoatsNetInGuestUpdates, data);
        Test(CheckReassignedWorkerLiftsTheSameNetAfterReloading, data);
        Test(CheckReleasingTheDockedBoatLetsTheWorkerUseItAfterAGuestDisconnects, data);
        Test(CheckLosingTheWorkerStopsTheSurvivingBoat, data);
    }

    private static void CheckWorkerBoatWaitsForTheSharedNetAnimations(GameData data) {
        var (world, _, boat, _, chest, worker) = FishingYard(data);
        world.SetDuty(worker, boat, JobKind.NetFishing, true);
        SafeTick(world, 60, .05f, until: () => worker.FishingTrip?.FishNetHandling != null);
        var cast = worker.FishingTrip?.FishNetHandling;
        Require(cast is { Collecting: false, Caught: 0 } && world.FishNets.Deployed.Count == 1 &&
            cast.Value.NetId == world.FishNets.Deployed[0].Id && cast.Value.Position == world.FishNets.Deployed[0].Position,
            "the worker should cast the actual net at its deployed position");
        var castFrom = boat.Pos;
        SafeTick(world, FishNetHandling.LandsAt - .10f, .05f);
        Require(boat.Pos == castFrom && worker.FishingTrip?.FishNetHandling == cast,
            "the hull should stay stopped until the shared cast reaches the water");

        SafeTick(world, 110, .05f, until: () => worker.FishingTrip?.FishNetHandling is { Collecting: true });
        var lift = worker.FishingTrip?.FishNetHandling;
        Require(lift is { Collecting: true, Caught: FishNets.CatchSize } && lift.Value.NetId == cast!.Value.NetId &&
            world.FishNets.Deployed.Count == 0, "the worker should animate lifting that net and its full catch");
        var update = new WorldUpdates().Capture(world);
        var guest = WorldUpdates.Read<Worker>(update[new EntryKey(EntryKey.Worker, worker.Id)]);
        Require(guest.FishingTrip?.FishNetHandling == lift, "guests should receive the haul timing, position and catch");
        var liftedFrom = boat.Pos;
        world.Deserialize(world.Serialize());
        boat = world.Find(boat.Id)!;
        chest = world.Find(chest.Id)!;
        worker = world.Workers.Single();
        SafeTick(world, FishNetHandling.EndsCollectionAt - .10f, .05f);
        Require(boat.Pos == liftedFrom && worker.FishingTrip?.FishNetHandling == lift,
            "a reloaded worker should finish hauling before rowing back");
        SafeTick(world, 45, .05f, until: () => chest.Inventory[FishingRod.RawFish] == FishNets.CatchSize);
        Require(chest.Inventory[FishingRod.RawFish] == FishNets.CatchSize, "the worker should still unload the whole catch");
    }

    private static void CheckLosingTheWorkerStopsTheSurvivingBoat(GameData data) {
        var (world, _, boat, _, _, worker) = FishingYard(data);
        world.SetDuty(worker, boat, JobKind.NetFishing, true);
        SafeTick(world, 30, .05f, until: () => worker.FishingTrip?.Phase == BoatFishingPhase.Outbound && boat.Boat!.Speed != 0);
        Require(boat.Boat is { PierId: 0 } sailing && sailing.Speed != 0,
            "the worker should be moving the boat before being lost at sea");
        world.Lose(worker);
        var abandoned = boat.Pos;
        world.Deserialize(world.Serialize());
        boat = world.Find(boat.Id)!;
        SafeTick(world, 2);
        Require(world.Workers.Count == 0 && boat.Pos == abandoned && boat.Boat is { Speed: 0, TurnSpeed: 0, Thrust: 0, Helm: 0 },
            "losing the worker should leave the surviving boat stopped at sea even after loading");
    }

    private static void CheckReleasingTheDockedBoatLetsTheWorkerUseItAfterAGuestDisconnects(GameData data) {
        var (world, pier, boat, rack, _, worker) = FishingYard(data);
        var guest = world.Arrive("boat-guest", 2);
        var landing = world.Boats.LandingPoint(boat)!.Value;
        world.As(guest, () => {
            world.Player = landing;
            Require(world.Boats.Board(boat), "the guest should board from the Pier");
        });
        SafeTick(world, Boats.StepSeconds + .01f);
        Require(guest.BoatId == boat.Id && guest.BoatStep == BoatStep.None, "the guest should settle in before leaving the game");
        world.Depart(guest.Id);
        world.Deserialize(world.Serialize());
        boat = world.Find(boat.Id)!;
        worker = world.Workers.Single();
        world.SetDuty(worker, boat, JobKind.NetFishing, true);
        SafeTick(world, 3);
        Require(worker.FishingTrip == null && world.Find(rack.Id)!.Inventory[FishNets.Item] == 1,
            "an absent guest should still reserve their seat before the boat is used and released");

        world.Player = world.Boats.LandingPoint(boat)!.Value;
        FishNetSteps.Board(world, boat);
        Require(world.Boats.Leave(), "the host should be able to leave the same boat at the Pier");
        SafeTick(world, 2);
        Require(world.Me.BoatId == 0 && boat.Boat!.PierId == pier.Id, "the host should have left that boat at the Pier");
        world.Deserialize(world.Serialize());
        boat = world.Find(boat.Id)!;
        worker = world.Workers.Single();
        SafeTick(world, 30, .05f, until: () => worker.FishingTrip?.Phase == BoatFishingPhase.Outbound);
        Require(worker.FishingTrip?.BoatId == boat.Id && worker.FishingTrip.Phase == BoatFishingPhase.Outbound,
            $"the worker should be free to use the released boat after reloading, status {worker.Status}");
        guest = world.Arrive("boat-guest", 2);
        Require(guest.BoatId == 0 && world.CanStand(guest.Pos) && guest.Pos.DistanceTo(landing) < 3,
            "the returning guest should be safely at the Pier while the worker uses the released boat");
    }

    private static void CheckPlayerLiftClearsTheWorkerBoatsNetInGuestUpdates(GameData data) {
        var (world, pier, workerBoat, _, _, worker) = FishingYard(data);
        var net = SetWorkerNet(world, worker, workerBoat);
        var playerBoat = world.Boats.PlaceDocked(pier, 0);
        world.Player = world.Boats.LandingPoint(playerBoat)!.Value;
        FishNetSteps.Board(world, playerBoat);
        FishNetSteps.SkipVoyage(world, playerBoat, net.Position + Terrain.Seaward * 2);
        var updates = new WorldUpdates();
        var key = new EntryKey(EntryKey.Thing, workerBoat.Id);
        var before = updates.Capture(world)[key];
        var guestBoat = WorldUpdates.Read<Thing>(before);
        Require(guestBoat.Boat?.FishingNet == net.Id, "the guest should know which net the worker set");
        Require(world.FishNets.Retrieve(net.Id) && workerBoat.Boat?.FishingNet == 0,
            "the player should lift the shared net and clear the host boat's reference");
        var after = updates.Capture(world)[key];
        Require(updates.SetNumbers(guestBoat, before, after) && guestBoat.Boat?.FishingNet == 0,
            $"the guest should also clear the boat's net, but it still points to {guestBoat.Boat?.FishingNet}");
    }

    private static void CheckReassignedWorkerLiftsTheSameNetAfterReloading(GameData data) {
        var (world, pier, original, rack, chest, worker) = FishingYard(data);
        var net = SetWorkerNet(world, worker, original);
        var replacement = world.Boats.PlaceDocked(pier, 1);
        world.SetDuty(worker, original, JobKind.NetFishing, false);
        world.SetDuty(worker, replacement, JobKind.NetFishing, true);
        world.Deserialize(world.Serialize());
        worker = world.Workers.Single();
        chest = world.Find(chest.Id)!;
        rack = world.Find(rack.Id)!;
        Require(world.FishNets.Find(net.Id) != null && rack.Inventory[FishNets.Item] == 0 &&
            World.HasDuty(worker, replacement.Id, JobKind.NetFishing) && !World.HasDuty(worker, original.Id, JobKind.NetFishing),
            "the reloaded settlement should have the only net out at sea and the worker assigned to the replacement boat");
        SafeTick(world, 90, .05f, until: () => worker.FishingTrip?.LiftNetId == net.Id);
        Require(worker.FishingTrip?.BoatId == replacement.Id && worker.FishingTrip.LiftNetId == net.Id,
            $"the worker should take the replacement boat for the same net, status {worker.Status}");
        SafeTick(world, 60, .05f, until: () => chest.Inventory[FishingRod.RawFish] > 0);
        Require(chest.Inventory[FishingRod.RawFish] == 4 && world.FishNets.Find(net.Id) == null && worker.Tool == FishNets.Item,
            $"the replacement boat should bring back the same net and all four Raw fish, status {worker.Status}");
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
        var guest = world.Arrive("dismissing-guest", 2);
        var dismiss = new Command(Verb.Fire, 0, worker.Id, "", 0, default);
        world.Run(guest, dismiss);
        Require(world.Workers.Contains(worker) && worker.FishingTrip?.BoatId == boat.Id,
            "the host must refuse a guest's dismissal while the worker is still offshore");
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
        guest = world.Arrive("dismissing-guest", 2);
        world.Run(guest, dismiss);
        Require(!world.Workers.Contains(worker) && boat.Boat.PierId == pier.Id,
            "the same worker can be dismissed once they have returned the boat and reached land");
    }
}
