using ChopChopMeow;
using Godot;
using static Checks;
using static MountainStairsSteps;
using static SetupSteps;
using static WorkerSteps;
using static WorldSteps;

internal static class MountainStairsChecks {
    internal static void Run(GameData data) {
        Test(CheckBuilderTrimsMarkedMountainStairs, data);
        Test(CheckWorkersDeliverAndFitTheNextMountainStairSegment, data);
        Test(CheckMountainStairsRejectHeadingDeepIntoHill, data);
        Test(CheckPlayersCarveAndWalkSuccessiveMountainStairs, data);
        Test(CheckAnOrdinaryAndHandsFullWorkerCanUseMountainStairsAfterLoading, data);
    }

    private static void CheckWorkersDeliverAndFitTheNextMountainStairSegment(GameData data) {
        var world = EmptyWorld(data);
        world.Player = Foot;
        Give(world, "steel_pick", 1);
        Give(world, "wood_hammer", 1);
        var first = Mark(world, Foot, FirstHeading);
        Carve(world, first);
        SupplyAndFit(world, first);
        WalkPlayerTo(world, FirstTop);
        var next = Mark(world, FirstTop, SecondHeading);
        Carve(world, next);
        var store = TakeEverything(world, world.Add(ThingKind.Chest, Foot + Vector2.Down * 3));
        var rack = TakeEverything(world, world.Add(ThingKind.Toolstation, store.Pos + Vector2.Down * 2));
        store.Inventory.Add("stone", 20);
        var hauler = AddWorker(world, store.Pos + Vector2.Down);
        var builder = AddWorker(world, rack.Pos + Vector2.Right);
        world.SetDuty(hauler, next, JobKind.Haul, true);
        world.SetDuty(builder, next, JobKind.Build, true);
        Work(world, 100, () => next.MountainStairStage == MountainStairStage.Supplied);
        Require(next.MountainStairStage == MountainStairStage.Supplied && store.Inventory["stone"] == 4 && hauler.Bag.Count == 0,
            $"the hauler should take 16 stone up the first flight and stop: {hauler.Status}, {store.Inventory["stone"]} stone left");
        Require(!world.CanStand(SecondTop) && next.Progress == 0, "delivering the stone should leave the steps closed until fitted");
        rack.Inventory.Add("steel_hammer", 1);
        Work(world, 100, () => next.MountainStairStage == MountainStairStage.Built);
        Require(world.CanStand(SecondTop) && next.MountainStairStage == MountainStairStage.Built, $"the builder should fetch a hammer and fit the second steps: {builder.Status}");
        Require(!World.HasDuty(hauler, next.Id) && !World.HasDuty(builder, next.Id), "the completed segment should release both workers");
    }

    private static void CheckBuilderTrimsMarkedMountainStairs(GameData data) {
        var world = EmptyWorld(data);
        world.Player = Foot + Vector2.Right * .7f;
        var site = Mark(world, Foot, FirstHeading);
        var rack = TakeEverything(world, world.Add(ThingKind.Toolstation, Foot + Vector2.Down * 3));
        var builder = AddWorker(world, rack.Pos + Vector2.Down);
        world.SetDuty(builder, site, JobKind.Build, true);
        Work(world, 10);
        Require(site.MountainStairStage == MountainStairStage.Marked && site.Progress == 0, "a builder needs a pickaxe to trim the rock");
        rack.Inventory.Add("steel_pick", 1);
        Work(world, 90, () => site.MountainStairStage == MountainStairStage.Carved);
        Require(site.MountainStairStage == MountainStairStage.Carved,
            $"the builder should fetch a pickaxe and trim the rock: {builder.Status}, at {builder.Pos} with '{builder.Tool}', rack at {rack.Pos}");
        Require(!world.CanStand(FirstTop), "the trimmed site stays closed to walking until the steps are built");
    }

    private static void CheckMountainStairsRejectHeadingDeepIntoHill(GameData data) {
        var world = EmptyWorld(data);
        world.Player = new Vector2(78.6f, 142);
        Require(world.Construction.Build(ThingKind.MountainStairs, new Vector2(78, 142), Mathf.Pi) == null,
            "aiming deep into the mountain should refuse a cut that cannot follow its surface");
    }

    private static void CheckPlayersCarveAndWalkSuccessiveMountainStairs(GameData data) {
        var world = EmptyWorld(data);
        var firstLanding = FirstTop;
        var nextLanding = SecondTop;
        var approach = Foot + new Vector2(.7f, 0);
        world.Player = approach;
        Require(world.Construction.Build(ThingKind.MountainStairs, Foot, 0) == null, "a plan aimed out into the valley must be refused");
        Require(world.Construction.Build(ThingKind.MountainStairs, firstLanding, Mathf.Pi) == null, "a site cannot begin in unreachable rock");
        var first = Mark(world, Foot, FirstHeading);
        Require(world.GatherBlock(first) != null && world.MountainStairs.Supply(first, "stone", 16) == 0, "a marked face needs trimming before taking supplies");
        Give(world, "steel_pick", 1);
        Give(world, "wood_hammer", 1);
        Carve(world, first);
        Require(!world.CanStand(firstLanding), "the carved landing stays closed until the steps are built");
        SupplyAndFit(world, first);
        WalkPlayerTo(world, firstLanding);
        Require(Mathf.IsEqualApprox(world.WalkingHeight(world.Player), 2.2f), "the first landing should be 2.2 m above the valley");
        var second = Mark(world, firstLanding + new Vector2(.1f, .1f), SecondHeading);
        Carve(world, second);
        SupplyAndFit(world, second);
        Require(Mathf.IsEqualApprox(world.WalkingHeight(new Vector2(131.30f, 78.30f)), 2.2f) &&
            Mathf.IsEqualApprox(world.WalkingHeight(new Vector2(130.747f, 77.875f)), 2.2f + MountainStairSegment.TreadRise),
            "a turn should continue directly into another tread rise across the joint");
        Require(Mathf.IsEqualApprox(world.WalkingHeight(new Vector2(132.04f, 77.56f)), 2.2f) &&
            Mathf.IsEqualApprox(world.WalkingHeight(new Vector2(131.46f, 77.13f)), 2.2f + MountainStairSegment.TreadRise),
            "the two segments should meet across the width of the stairs");
        WalkPlayerTo(world, nextLanding);
        Require(Mathf.IsEqualApprox(world.WalkingHeight(world.Player), 4.4f), "the second landing should be 4.4 m above the valley");
        WalkPlayerTo(world, firstLanding);
        WalkPlayerTo(world, approach);
        Require(Mathf.IsZeroApprox(world.WalkingHeight(world.Player)), "the player should be back on the valley floor");
    }

    private static void CheckAnOrdinaryAndHandsFullWorkerCanUseMountainStairsAfterLoading(GameData data) {
        var world = EmptyWorld(data);
        var start = Foot + Vector2.Right;
        var landing = SecondTop;
        world.Player = Foot;
        Give(world, "steel_pick", 1);
        Give(world, "wood_hammer", 1);
        var first = Mark(world, Foot, FirstHeading);
        Carve(world, first);
        SupplyAndFit(world, first);
        world.Player = FirstTop;
        var second = Mark(world, world.Player, SecondHeading);
        Carve(world, second);
        string carved = world.Serialize();
        SupplyAndFit(world, second);
        Require(world.CanStand(landing), "finishing the steps should open the upper landing");
        world.Deserialize(carved);
        Require(world.ThingsOf(ThingKind.MountainStairs).Count == 2 && !world.CanStand(landing), "a carved segment should reload closed");
        SupplyAndFit(world, world.ThingsOf(ThingKind.MountainStairs)[1]);
        string built = world.Serialize();
        world = EmptyWorld(data);
        world.Deserialize(built);
        var worker = AddWorker(world, start);
        worker.Bag.Add("stone", 6);
        WalkLoadedWorkerTo(world, worker, landing);
        Require(worker.Bag["stone"] == 6, "the ordinary load should reach the upper landing intact");
        worker.Bag.Remove("stone", 6);
        string barrel = StockVessel(world, worker.Bag, Barrel.Item, Water.Liquid, Barrel.Capacity);
        WalkLoadedWorkerTo(world, worker, start);
        WalkLoadedWorkerTo(world, worker, landing);
        Require(Vessels.LitersIn(worker.Bag.Object(barrel)) == Barrel.Capacity, "a full-handed worker should keep their load in both directions");
    }
}
