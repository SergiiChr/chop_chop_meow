using System.Collections.Generic;
using ChopChopMeow;
using Godot;
using static Checks;
using static PierSteps;
using static SetupSteps;
using static WorldSteps;

public static class PierChecks {
    public static void Run(GameData data) {
        Test(CheckPierFitsCurvedShore, data);
        Test(CheckPierLeavesEverySandSquareDiggable, data);
        Test(CheckTheDeckAndStepsMatchTheModel, data);
        Test(CheckMarkedPierTakesMaterialsImmediately, data);
        Test(CheckPartlySuppliedPierResumesDeliveries, data);
        Test(CheckWorkerBuildsPierAndHaulsForDryDock, data);
        Test(CheckWorkersHandOffTheSameHull, data);
        Test(CheckPlayersTakeTurnsAndKeepHullProgress, data);
        Test(CheckLoadingFreesPlayerShedsAndRetainsBothHulls, data);
        Test(CheckShedMakesThreeBoats, data);
        Test(CheckLaunchWaitsForTheReservedBerthToClear, data);
    }

    private static void CheckPierFitsCurvedShore(GameData data) {
        foreach (float across in new[] { -25f, -5, 0, 15, 30 }) {
            var world = EmptyWorld(data);
            var pier = MarkPier(world, across);
            var bank = PierSite.Approach(pier);
            Require(world.CanStand(bank) && !Terrain.Sea(bank), "the Pier needs a dry approach");
            Require(!world.CanStand(PierSite.Door(pier)) && Terrain.Sea(PierSite.Door(pier)), "the closed Pier must not create walkable water");
            pier.PierStage = PierStage.Open;
            Require(world.CanStand(PierSite.Door(pier)), "an open Pier must be walkable");
            Require(world.CanStand(pier.ToWorld(new Vector2(-7, -3))), "the sand beside its approach must stay available");
            Require(world.Construction.Build(ThingKind.Pier, world.Player) == null, "a Pier must not overlap another Pier");
        }
        var inland = EmptyWorld(data);
        Require(inland.Construction.Build(ThingKind.Pier, inland.Player) == null, "a Pier must not go up away from the sea");
    }

    private static void CheckPierLeavesEverySandSquareDiggable(GameData data) {
        var world = EmptyWorld(data);
        var anchor = PierSite.Snap(Terrain.Point(0, 0)).Round();
        RunUntil(world, 4 * data.DaySeconds);
        SandSteps.EquipBeachShovel(world);
        var dune = new List<Vector2>();
        for (int x = -8; x <= 8; x++)
            for (int y = -8; y <= 8; y++) {
                var square = anchor + new Vector2(x, y);
                if (Beach.IsSand(square) && world.Holes.Block(square) == null) dune.Add(square);
            }
        var pier = PlaceFinishedPier(world);
        Require(dune.Count > 10, "the test must cover a stretch of the beach");
        foreach (var square in dune) Require(world.Holes.Block(square) == null, $"sand {square} must stay collectible with the Pier in place");

        var under = pier.ToWorld(new Vector2(PierSite.Shed.X, PierSite.StairCenter(2))).Round();
        Require(dune.Contains(under) && PierSite.CoversTile(pier, under), "the stair must overlap a collectible sand square");
        world.Player = under - PierSite.Seaward(pier) * .7f;
        SandSteps.DigSand(world, under, 1);
        var beside = pier.ToWorld(new Vector2(-5.8f, -2.5f)).Round();
        world.Player = beside - PierSite.Seaward(pier) * .7f;
        SandSteps.DigSand(world, beside, 2);
        Require(world.Backpack[Beach.Sand] == Beach.SandPerSquare * 2, "both beneath and beside the steps must yield their usual sand");
    }

    private static void CheckTheDeckAndStepsMatchTheModel(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        for (int i = 0; i < PierSite.StairCount; i++) {
            var tread = pier.ToWorld(new Vector2(PierSite.Shed.X, PierSite.StairCenter(i)));
            Require(world.Piers.Height(tread) == PierSite.StairTop(i), "walking height must match each of the modeled stair treads");
        }
        var finger = pier.ToWorld(new Vector2(0, 8));
        Require(world.Piers.Height(finger) == PierSite.DeckHeight && Terrain.BedDepth(finger) > .4f,
            "the offshore part of the deck keeps its full height above the deeper sea bed");
        Require(!world.CanStand(pier.ToWorld(new Vector2(PierSite.Shed.X, 5))),
            "the slip beyond the deck cutout must be open water, not an invisible floor");
        Require(world.Construction.PlacementBlock(ThingKind.Hole, finger.Round()) == "Leave the Pier deck and steps clear.",
            "the shovel may not make a planting hole through the deck");
    }

    private static void CheckMarkedPierTakesMaterialsImmediately(GameData data) {
        var world = EmptyWorld(data);
        var pier = MarkPier(world);
        world.Player = PierSite.Approach(pier);
        Require(world.Piers.Need(pier, "planks") == 100 && world.Piers.Need(pier, "stone_brick") == 100,
            "a newly marked Pier must immediately request both building materials");
        Give(world, "planks", 110);
        Give(world, "stone_brick", 100);
        Require(world.Piers.Supply(pier, "planks", 110) == 100 && world.Backpack["planks"] == 10, "the Pier must take exactly 100 planks");
        Require(world.Piers.Supply(pier, "stone_brick", 100) == 100, "the Pier must take both stacks of stone bricks");
        world.Tick(.05f);
        Require(pier.PierStage == PierStage.Supplied && pier.Inventory.Count == 0, "the Pier must spend its delivered materials");
        world.Gather(pier, world.Piers.StageSeconds);
        Require(pier.PierStage == PierStage.Supplied, "fitting the Pier requires a hammer");
        Give(world, "wood_hammer", 1);
        world.Gather(pier, world.Piers.StageSeconds);
        Require(pier.PierStage == PierStage.Open, "fitting a supplied Pier opens it");
    }

    private static void CheckPartlySuppliedPierResumesDeliveries(GameData data) {
        foreach (var stage in new[] { PierStage.Marked, PierStage.Prepared }) {
            var world = EmptyWorld(data);
            var pier = MarkPier(world);
            pier.PierStage = stage;
            pier.Progress = 7;
            pier.Inventory.Add("planks", 40);
            world.Deserialize(world.Serialize());
            pier = world.Find(pier.Id)!;
            world.Player = PierSite.Approach(pier);
            Give(world, "planks", 60);
            Give(world, "stone_brick", 100);
            Require(world.Piers.Supply(pier, "planks", 60) == 60 && world.Piers.Supply(pier, "stone_brick", 100) == 100,
                "the site must credit saved deliveries and take the balance");
            world.Tick(.05f);
            Require(pier.PierStage == PierStage.Supplied && pier.Progress == 0, "hammer work must start fresh after the remaining materials arrive");
        }
    }

    private static void CheckWorkerBuildsPierAndHaulsForDryDock(GameData data) {
        var world = FundedWorld(data);
        var pier = MarkPier(world, 15);
        var rack = TakeEverything(world, world.Add(ThingKind.Toolstation, pier.ToWorld(new Vector2(-1f, -4))));
        rack.Inventory.Add("wood_hammer", 1);
        var store = TakeEverything(world, world.Add(ThingKind.Chest, pier.ToWorld(new Vector2(-4, -4))));
        var boatStore = TakeEverything(world, world.Add(ThingKind.Chest, pier.ToWorld(new Vector2(-4, -6))));
        foreach (var (item, amount) in data.PierMaterials)
            Require(store.Inventory.Add(item, amount) == amount, "the chest must hold the Pier materials");
        foreach (var (item, amount) in data.BoatMaterials)
            Require(boatStore.Inventory.Add(item, amount) == amount, "another chest must hold the boat materials");
        var worker = AddWorker(world, store.Pos);
        world.SetDuty(worker, pier, JobKind.Haul, true);
        Work(world, data.DaySeconds, () => pier.PierStage == PierStage.Supplied);
        Require(pier.PierStage == PierStage.Supplied, $"a hauler alone must supply a newly marked Pier: {worker.Status}");
        world.SetDuty(worker, pier, JobKind.Build, true);
        Work(world, data.DaySeconds * 4, () => pier.PierStage == PierStage.Open);
        Require(pier.PierStage == PierStage.Open, $"one worker with storage and tools must build the Pier: {pier.PierStage} {worker.Status}");
        Work(world, 25);
        foreach (var (item, amount) in data.BoatMaterials)
            Require(store.Inventory[item] + boatStore.Inventory[item] == amount, "workers must leave boat materials in storage until the boat is marked");
        Require(pier.Inventory.Count == 0 && pier.BoatBerth == 0, "a newly opened Pier waits for its first boat");
        world.Piers.SetBoatMark(pier, true);
        Work(world, data.DaySeconds * 2, () => pier.BoatBuilder == -worker.Id);
        Require(pier.BoatBuilder == -worker.Id, "the marked boat should be supplied and started by the worker");
        world.Piers.SetBoatMark(pier, false);
        Work(world, data.DaySeconds * 2, () => world.Boats.Docked(pier, 0) != null);
        Require(world.Boats.Docked(pier, 0) != null && store.Inventory.Count + boatStore.Inventory.Count == 0,
            $"the worker must haul the boat materials, enter the shed and launch its hull: {worker.Status}");
    }

    private static void CheckWorkersHandOffTheSameHull(GameData data) {
        var world = FundedWorld(data);
        var pier = PlaceFinishedPier(world);
        SupplyHull(world, pier);
        world.Piers.SetBoatMark(pier, true);
        var first = AddWorker(world, PierSite.Approach(pier));
        var second = AddWorker(world, PierSite.Approach(pier) + Terrain.Sideways);
        world.SetDuty(first, pier, JobKind.Build, true);
        world.SetDuty(second, pier, JobKind.Build, true);
        Work(world, 7, () => pier.BoatBuilder != 0);
        Require(pier.BoatBuilder == -first.Id || pier.BoatBuilder == -second.Id, "one worker must reach and start work inside the shed");
        var builder = pier.BoatBuilder == -first.Id ? first : second;
        var waiting = builder == first ? second : first;
        float before = pier.BoatProgress;
        world.Tick(.6f);
        Require(Mathf.IsEqualApprox(pier.BoatProgress - before, .6f / Piers.BoatSeconds(BoatStage.Keel)),
            "with two assigned workers only the one in the shed may advance the hull");
        world.Player = PierSite.Door(pier);
        world.Piers.StartBoat(pier);
        Require(world.Me.PierShed == 0, "a player cannot enter and displace a worker building a hull");
        world.SetDuty(builder, pier, JobKind.Build, false);
        Work(world, 7, () => pier.BoatBuilder == -waiting.Id);
        Require(pier.BoatBuilder == -waiting.Id && pier.BoatProgress > before && pier.BoatBerth == 1,
            "a reassigned worker releases the shed and the waiting worker continues the same supplied hull");
    }

    private static void CheckPlayersTakeTurnsAndKeepHullProgress(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        SupplyHull(world, pier);
        Give(world, "stone", 2);
        Require(world.Craft("stone_chisel"), "a hand recipe must be queued before entering");
        world.Player = PierSite.Door(pier);
        world.Piers.StartBoat(pier);
        Require(world.Me.PierShed == pier.Id, "the builder must enter the shed");
        var stand = world.Player;
        world.MovePlayer(Vector2.Up);
        Require(world.Player == stand, "movement must lock when work starts");
        world.Tick(2);
        float progress = pier.BoatProgress;
        Require(world.CraftTime == 0 && world.CraftRate == 0, "fitting a hull must pause hand crafting");
        var neighbor = world.Arrive("neighbor", 2);
        using (world.ActAs(neighbor)) {
            world.Player = PierSite.Door(pier);
            world.Piers.StartBoat(pier);
            Require(neighbor.PierShed == 0, "only one player may build a hull at a time");
        }
        world.Piers.Leave();
        Require(progress > 0 && pier.BoatProgress == progress && world.Player == PierSite.Door(pier), "leaving should return the builder to the door and keep unfinished work");
        using (world.ActAs(neighbor)) {
            world.Piers.StartBoat(pier);
            world.Tick(1);
            Require(neighbor.PierShed == pier.Id && pier.BoatProgress > progress, "a new builder should resume the very same hull");
        }
        world.Depart(neighbor.Id);
        Require(pier.BoatBuilder == 0 && pier.BoatProgress > progress, "disconnecting should free the shed without losing work");
    }

    private static void CheckLoadingFreesPlayerShedsAndRetainsBothHulls(GameData data) {
        var world = EmptyWorld(data);
        world.Vacate();
        var owner = world.Arrive("owner", 41);
        var guest = world.Arrive("guest", 76);
        var first = PlaceFinishedPier(world);
        var second = PlaceFinishedPier(world, 20);
        foreach (var (builder, pier) in new[] { (owner, first), (guest, second) }) {
            using var actor = world.ActAs(builder);
            SupplyHull(world, pier);
            world.Player = PierSite.Door(pier);
            world.Piers.StartBoat(pier);
        }
        world.Tick(1);
        world.Deserialize(world.Serialize());
        world.Vacate();
        world.Arrive("owner", 53);
        foreach (var old in new[] { first, second }) {
            var pier = world.Find(old.Id)!;
            Require(pier.BoatBuilder == 0 && pier.BoatProgress > 0 && pier.BoatProgress == old.BoatProgress,
                "loading must release every player's shed and retain that hull's work, even before its builder rejoins");
            world.Player = PierSite.Door(pier);
            world.Piers.StartBoat(pier);
            Require(pier.BoatBuilder == 53, "the returning player must be able to resume either hull with their new peer ID");
            world.Piers.Leave();
        }
    }

    private static void CheckShedMakesThreeBoats(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        for (int berth = 0; berth < 3; berth++) {
            SupplyHull(world, pier);
            Require(pier.BoatBerth == 0 && pier.Inventory.Has(data.BoatMaterials), "an unmarked boat waits for its builder before spending anything");
            world.Player = PierSite.Door(pier);
            world.Piers.StartBoat(pier);
            Require(pier.BoatBerth == berth + 1, "starting the next hull must reserve an unoccupied berth");
            world.Tick(Piers.BoatSeconds(BoatStage.Keel) + .1f);
            Require(pier.BoatStage == BoatStage.Planking, "fitting the keel and ribs must finish before planking");
            world.Tick(Piers.BoatSeconds(BoatStage.Planking) + .1f);
            Require(pier.BoatStage == BoatStage.Launch, "planking must finish before launch");
            world.Tick(1);
            Require(pier.BoatProgress > 0 && world.Player == PierSite.BuilderStand(pier), "launch work should move the builder as the hull is pushed");
            world.Tick(Piers.BoatSeconds(BoatStage.Launch));
            Require(world.Boats.Docked(pier, berth) != null && world.Me.PierShed == 0, "launching must put the boat in its berth and release the player");
        }
        world.Piers.SetBoatMark(pier, true);
        Require(world.Piers.Need(pier, "planks", hauling: true) == 0, "a full dock must stop requesting another load");
        world.Deserialize(world.Serialize());
        pier = world.Find(pier.Id)!;
        Require(pier.BoatMarked, "the boat recipe must keep its hard hat when the settlement reloads");
        SupplyHull(world, pier);
        Require(pier.BoatBerth == 0 && world.Piers.BoatBlock(pier) == "All three berths are taken.", "a fourth hull must not start until a berth opens");
    }
    private static void CheckLaunchWaitsForTheReservedBerthToClear(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        SupplyHull(world, pier);
        world.Player = PierSite.Door(pier);
        world.Piers.StartBoat(pier);
        world.Tick(Piers.BoatSeconds(BoatStage.Keel) + .1f);
        world.Tick(Piers.BoatSeconds(BoatStage.Planking) + .1f);
        var loose = world.Add(ThingKind.Boat, world.Boats.DockPoint(pier, 0));
        world.Tick(Piers.BoatSeconds(BoatStage.Launch) + .1f);
        Require(world.Piers.LaunchBlocked(pier) && world.Boats.Docked(pier, 0) == null && world.ThingsOf(ThingKind.Boat).Count == 1,
            "a boat passing through a reserved berth must stop a launch without displacing either hull");
        loose.Pos += PierSite.Seaward(pier) * 16;
        world.Tick(.1f);
        Require(world.Boats.Docked(pier, 0) != null && world.Me.PierShed == 0, "the finished hull must launch as soon as the berth clears");
    }

}
