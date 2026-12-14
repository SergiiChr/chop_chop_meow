using ChopChopMeow;
using Godot;
using static Checks;
using static MountainStairsSteps;
using static SetupSteps;
using static WorkerSteps;
using static WorldSteps;

internal static class MountainStairsChecks {
    internal static void Run(GameData data) {
        Test(CheckPlayersCarveAndWalkSuccessiveMountainStairs, data);
        Test(CheckAnOrdinaryAndHandsFullWorkerCanUseMountainStairsAfterLoading, data);
    }

    private static void CheckPlayersCarveAndWalkSuccessiveMountainStairs(GameData data) {
        var world = EmptyWorld(data);
        var firstLanding = new Vector2(71, 142);
        var nextLanding = new Vector2(66.05f, 146.95f);
        var approach = Foot + new Vector2(.7f, 0);
        world.Player = approach;
        Require(world.Construction.Build(ThingKind.MountainStairs, Foot, 0) == null, "a plan aimed out into the valley must be refused");
        Require(world.Construction.Build(ThingKind.MountainStairs, firstLanding, Mathf.Pi) == null, "a site cannot begin in unreachable rock");
        var first = Mark(world, Foot, Mathf.Pi);
        Require(world.GatherBlock(first) != null && !world.MountainStairs.BuildSteps(first), "a marked face needs a pickaxe before steps can be built");
        Give(world, "steel_pick", 1);
        Carve(world, first);
        Require(!world.CanStand(firstLanding), "the carved landing stays closed until the steps are built");
        Require(world.MountainStairs.BuildSteps(first), "the cut stone should build the steps");
        WalkPlayerTo(world, firstLanding);
        Require(Mathf.IsEqualApprox(world.WalkingHeight(world.Player), 2.2f), "the first landing should be 2.2 m above the valley");
        var second = Mark(world, firstLanding + new Vector2(.1f, .1f), 3 * Mathf.Pi / 4);
        Carve(world, second);
        Require(world.MountainStairs.BuildSteps(second), "steps should build from the connected landing");
        WalkPlayerTo(world, nextLanding);
        Require(Mathf.IsEqualApprox(world.WalkingHeight(world.Player), 4.4f), "the second landing should be 4.4 m above the valley");
        WalkPlayerTo(world, firstLanding);
        WalkPlayerTo(world, approach);
        Require(Mathf.IsZeroApprox(world.WalkingHeight(world.Player)), "the player should be back on the valley floor");
    }

    private static void CheckAnOrdinaryAndHandsFullWorkerCanUseMountainStairsAfterLoading(GameData data) {
        var world = EmptyWorld(data);
        var start = new Vector2(79, 141);
        var landing = new Vector2(66.05f, 146.95f);
        world.Player = Foot;
        Give(world, "steel_pick", 1);
        var first = Mark(world, Foot, Mathf.Pi);
        Carve(world, first);
        Require(world.MountainStairs.BuildSteps(first), "the first segment should open");
        world.Player = new Vector2(71, 142);
        var second = Mark(world, world.Player, 3 * Mathf.Pi / 4);
        Carve(world, second);
        string carved = world.Serialize();
        Require(world.MountainStairs.BuildSteps(second) && world.CanStand(landing), "finishing the cut should open the upper landing");
        world.Deserialize(carved);
        Require(world.ThingsOf(ThingKind.MountainStairs).Count == 2 && !world.CanStand(landing), "a carved segment should reload closed");
        Require(world.MountainStairs.BuildSteps(world.ThingsOf(ThingKind.MountainStairs)[1]), "the carved segment should still be buildable");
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
