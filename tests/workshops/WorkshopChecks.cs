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
        Test(CheckHaulerBringsOnlyMissingComponentsToTheReceivingShelf, data);
        Test(WorkshopModelChecks.Check, data);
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
        Require(world.Workshops.Work(workshop, 1) && workshop.Inventory["steel_parts"] == 0, "starting work should fit the parts from the shelf once");
        Require(!world.Construction.Dismantle(workshop), "the Workshop should stay up while work is in it");
        string save = world.Serialize();
        Require(world.Workshops.Work(workshop, 1), "the first step should finish");
        world.Deserialize(save);
        workshop = world.Find(workshop.Id)!;
        Require(workshop.WorkshopWork is { Step: 0, Progress: .5f }, "loading should restore the half-finished first step");
        Require(world.Workshops.Work(workshop, 1) && !world.Workshops.Work(workshop, 1), "work should resume without paying twice, then wait for the next part");
        WorkshopSteps.Deliver(world, workshop, "steel_sheet", 1);
        Require(world.Workshops.Work(workshop, 2), "the other component should finish the assembly");
        var obstacle = world.Add(ThingKind.Crate, new Vector2(26, 33));
        Require(!world.Workshops.Work(workshop, 3), "an obstruction should hold the assembly at the bay");
        obstacle.Pos += new Vector2(5, 0);
        Require(world.Workshops.Work(workshop, 3), "a clear exit should let the assembly move out");
        Require(!world.Workshops.Release(workshop, _ => false), "a declined handoff should leave the assembly ready");
        Require(world.Workshops.Release(workshop, at => at.IsEqualApprox(new Vector2(26, 33.2f))), "the assembly should be handed off outside the opening");
        Require(!world.Workshops.Release(workshop, _ => true), "the same assembly should only be released once");
    }

    private static void CheckHaulerBringsOnlyMissingComponentsToTheReceivingShelf(GameData data) {
        using var project = WorkshopSteps.RegisterReviewProject(data);
        var world = EmptyWorld(data);
        var workshop = WorkshopSteps.BuildWorkshop(world);
        var chest = world.Add(ThingKind.Chest, new Vector2(21, 31));
        Give(world, "steel_parts", 4);
        world.Transfer(world.Backpack, chest.Inventory, "steel_parts", 4);
        var worker = Staff(world, workshop, JobKind.Haul);
        Require(world.Workshops.Start(workshop, WorkshopSteps.Project), "the Workshop should reserve its bay");
        Work(world, 35, () => workshop.Inventory["steel_parts"] >= 2);
        Require(workshop.Inventory["steel_parts"] == 2 && chest.Inventory["steel_parts"] == 2,
            $"the hauler should bring two components to the shelf, which holds {workshop.Inventory["steel_parts"]}. The hauler says {worker.Status} at {worker.Pos} with {worker.Bag["steel_parts"]}. The chest holds {chest.Inventory["steel_parts"]}.");
    }
}
