using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorkerSteps;
using static WorldSteps;

/// <summary>Building a Workshop and using the work bay.</summary>
public static class WorkshopChecks {
    public static void Run(GameData data) {
        Test(CheckWorkshopCanBeBuiltAndWalkedThrough, data);
        Test(CheckWorkshopLeavesRoomForTheWholeExit, data);
        Test(CheckWorkshopLeavesMountainStairsClearOfItsExit, data);
        Test(CheckAssemblySurvivesLoadingAndWaitsForClearCheckout, data);
        Test(CheckWorkerTakesOverWhenTheBuilderLeaves, data);
        Test(CheckHaulerBringsOnlyMissingComponentsToTheReceivingShelf, data);
        Test(WorkshopModelChecks.Check, data);
        Test(WorkshopModelChecks.Builders, data);
    }

    private static void CheckWorkshopCanBeBuiltAndWalkedThrough(GameData data) {
        var world = EmptyWorld(data);
        const ThingKind kind = ThingKind.Workshop;
        Require(data.Buildings.ContainsKey(kind), "the Workshop should have a starting building plan");
        var at = new Vector2(26, 26);
        world.Player = at + new Vector2(5, 0);
        Give(world, "wood", 32);
        Give(world, "stone", 24);
        var workshop = world.Construction.Build(kind, at, Mathf.Pi / 2);
        Require(workshop != null, "a rotated Workshop should go up in a dry clearing with its front and sides clear");
        Require(world.Backpack["wood"] == 0 && world.Backpack["stone"] == 0, "building the Workshop should spend its wood and stone");
        for (int step = -14; step <= 4; step++)
            Require(world.CanStand(at + new Vector2(step * .5f, 0)), "the turned exit and center of the bay should be walkable");
        Require(world.CanStand(workshop.ToWorld(new Vector2(-2.08f, -1.78f))), "a hauler should be able to stand beside the receiving shelf");
        Require(!world.CanStand(workshop.ToWorld(new Vector2(-2.9f, -1.8f))), "a person should stop at the receiving shelf");
        Give(world, "wood", 8);
        world.Player = workshop.ToWorld(new Vector2(2, 4));
        Require(world.Construction.Build(ThingKind.Chest, workshop.ToWorld(new Vector2(0, 6))) == null, "a chest must leave the Workshop exit clear");
    }

    private static void CheckWorkshopLeavesRoomForTheWholeExit(GameData data) {
        for (int turn = 0; turn < 4; turn++) {
            var world = EmptyWorld(data);
            var center = new Vector2(26, 26);
            float rotation = turn * Mathf.Pi / 2;
            world.Player = center + new Vector2(0, 5).Rotated(rotation);
            Give(world, "wood", 32);
            Give(world, "stone", 24);
            var obstruction = world.Add(ThingKind.Stone, center + new Vector2(1.8f, 8.8f).Rotated(rotation), 30);
            Require(world.Construction.Build(ThingKind.Workshop, center, rotation) == null, "a rock at the far side of the apron should refuse a turned plan");
            Require(world.Backpack["wood"] == 32, "a blocked plan should cost nothing");
            obstruction.Pos = center + new Vector2(3.7f, 8.8f).Rotated(rotation);
            Require(world.Construction.Build(ThingKind.Workshop, center, rotation) != null, "a rock clear of the apron should leave the turned plan buildable");
        }
    }

    private static void CheckWorkshopLeavesMountainStairsClearOfItsExit(GameData data) {
        var world = EmptyWorld(data);
        world.Player = new Vector2(26, 31);
        Give(world, "wood", 32);
        Give(world, "stone", 24);
        world.Add(ThingKind.MountainStairs, new Vector2(20, 33));
        Require(world.Construction.Build(ThingKind.Workshop, new Vector2(26, 26)) == null,
            "the Workshop should leave stairs clear even when only the far end of the stairs touches its apron");
    }

    private static void CheckAssemblySurvivesLoadingAndWaitsForClearCheckout(GameData data) {
        using var project = WorkshopSteps.RegisterReviewProject(data);
        var world = EmptyWorld(data);
        var workshop = WorkshopSteps.BuildWorkshop(world);
        WorkshopSteps.Deliver(world, workshop, "steel_parts", 2);
        Require(world.Workshops.Start(workshop, WorkshopSteps.Project), "the empty bay should accept a registered project");
        Require(!world.Workshops.Start(workshop, WorkshopSteps.Project), "the occupied bay should refuse another assembly");
        Require(!world.Workshops.Work(workshop, world.Me, 1) && workshop.Inventory["steel_parts"] == 2, "the bay must wait for a builder before spending parts");
        world.Player = workshop.ToWorld(WorkshopSite.WorkStand);
        Require(world.Workshops.Work(workshop, world.Me, 1) && workshop.Inventory["steel_parts"] == 0, "starting work should fit the parts from the shelf once");
        Require(!world.Construction.Dismantle(workshop), "the Workshop should stay up while work is in it");
        string save = world.Serialize();
        Require(world.Workshops.Work(workshop, world.Me, 1), "the first step should finish");
        world.Deserialize(save);
        workshop = world.Find(workshop.Id)!;
        Require(workshop.WorkshopWork is { Step: 0, Progress: .5f, Builder: 0 }, "loading should restore the half-finished first step without binding an old peer id");
        Require(world.Workshops.Work(workshop, world.Me, 1) && !world.Workshops.Work(workshop, world.Me, 1), "work should resume without paying twice, then wait for the next part");
        WorkshopSteps.Deliver(world, workshop, "steel_sheet", 1);
        Require(world.Workshops.Work(workshop, world.Me, 2), "the other component should finish the assembly");
        var obstacle = world.Add(ThingKind.Crate, new Vector2(26, 33));
        Require(!world.Workshops.Work(workshop, world.Me, Workshops.CheckoutSeconds), "an obstruction should hold the assembly at the bay");
        obstacle.Pos += new Vector2(5, 0);
        Require(world.Workshops.Work(workshop, world.Me, Workshops.CheckoutSeconds), "a clear exit should let the assembly move out");
        Require(!world.Workshops.Release(workshop, _ => false), "a declined handoff should leave the assembly ready");
        Require(world.Workshops.Release(workshop, at => at.IsEqualApprox(new Vector2(26, 33.2f))), "the assembly should be handed off outside the opening");
        Require(!world.Workshops.Release(workshop, _ => true), "the same assembly should only be released once");
    }

    private static void CheckWorkerTakesOverWhenTheBuilderLeaves(GameData data) {
        using var project = WorkshopSteps.RegisterReviewProject(data);
        var world = EmptyWorld(data);
        var workshop = WorkshopSteps.BuildWorkshop(world);
        WorkshopSteps.Deliver(world, workshop, "steel_parts", 2);
        world.Player = workshop.ToWorld(WorkshopSite.WorkStand);
        Require(world.Workshops.Start(workshop, WorkshopSteps.Project) && world.Workshops.Work(workshop, world.Me, 1),
            "the player should carry a part from the shelf");
        var worker = AddWorker(world, world.Player);
        worker.Assignment = workshop.Id;
        Require(!world.Workshops.Work(workshop, worker, .5f), "two builders cannot work on the same part together");
        var host = new WorldUpdates();
        var guest = new WorldUpdates();
        var before = host.Capture(world);
        var snapshot = guest.Merge(null, host.Delta(before, null));
        var key = new EntryKey(EntryKey.Thing, workshop.Id);
        Require(WorldUpdates.Read<Thing>(snapshot[key]).WorkshopWork?.Builder == world.Me.Id, "a guest should see who is carrying the part");
        world.Player += Vector2.Right * 5;
        world.Tick(.1f);
        world.Tick(.1f);
        Require(!world.Workshops.Work(workshop, world.Me, .5f) && workshop.WorkshopWork is { Builder: 0, Progress: .5f },
            "the assembly should wait at the same stage after the player leaves");
        worker.Pos = world.Workshops.BuilderStand(workshop);
        worker.Assignment = workshop.Id;
        Require(world.Workshops.Work(workshop, worker, .5f), "the assigned worker should resume without spending more parts");
        snapshot = guest.Merge(snapshot, host.Delta(host.Capture(world), before));
        var resumed = WorldUpdates.Read<Thing>(snapshot[key]).WorkshopWork;
        Require(resumed?.Builder == -worker.Id && resumed.Progress == .75f, "a guest should see the worker fitting the part");
    }

    private static void CheckHaulerBringsOnlyMissingComponentsToTheReceivingShelf(GameData data) {
        using var project = WorkshopSteps.RegisterReviewProject(data);
        var world = EmptyWorld(data);
        var workshop = WorkshopSteps.BuildWorkshop(world);
        var chest = world.Add(ThingKind.Chest, new Vector2(21, 31));
        Give(world, "steel_parts", 4);
        world.Transfer(world.Backpack, chest.Inventory, "steel_parts", 4);
        Give(world, "steel_sheet", 1);
        world.Transfer(world.Backpack, chest.Inventory, "steel_sheet", 1);
        var worker = Staff(world, workshop, JobKind.Haul);
        Require(world.Workshops.Start(workshop, WorkshopSteps.Project), "the Workshop should reserve its bay");
        Work(world, 35, () => workshop.Inventory["steel_parts"] >= 2);
        Require(workshop.Inventory["steel_parts"] == 2 && chest.Inventory["steel_parts"] == 2,
            $"the hauler should bring two components to the shelf, which holds {workshop.Inventory["steel_parts"]}. The hauler says {worker.Status} at {worker.Pos} with {worker.Bag["steel_parts"]}. The chest holds {chest.Inventory["steel_parts"]}.");
        world.Player = world.Workshops.BuilderStand(workshop);
        Require(world.Workshops.Work(workshop, world.Me, 2), "the builder should finish the first step with the delivered parts");
        Work(world, 35, () => worker.Bag["steel_sheet"] == 1);
        Require(worker.Bag["steel_sheet"] == 1, "the hauler should collect the sheet for the second step");
        // The return trip can take the hauler just past the outside corner of the side wall.
        worker.Pos = workshop.ToWorld(new Vector2(-3.64f, 4.24f));
        Require(world.CanStand(worker.Pos), "the worker should be clear of the corner");
        Work(world, 35, () => workshop.Inventory["steel_sheet"] == 1);
        Require(workshop.Inventory["steel_sheet"] == 1,
            $"the hauler should come back with the sheet. {worker.Status} at {worker.Pos} with {worker.Bag["steel_sheet"]} heading to {worker.RouteTarget} via {worker.Route.Count} points.");
    }
}
