using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static MountainStairsSteps;
using static SetupSteps;
using static WorkerSteps;
using static WorldSteps;

internal static class VolcanoCraterChecks {
    internal static void Run(GameData data) => Test(CheckPlayersReachTheVolcanoCraterAndBringSulfurBack, data);

    private static void CheckPlayersReachTheVolcanoCraterAndBringSulfurBack(GameData data) {
        var world = new World(data);
        Vector2[] bases = [new(78, 142), new(71, 142), new(66.05f, 146.95f)];
        float[] headings = [Mathf.Pi, 3 * Mathf.Pi / 4, 3 * Mathf.Pi / 4];
        var approach = new Vector2(79, 142);
        var summit = new Vector2(61.10f, 151.90f);
        var craterFloor = new Vector2(55.5f, 157.5f);
        Require(!world.CanStand(summit), "the crater's entrance should need a completed route from the valley");
        world.Player = approach;
        Give(world, "steel_pick", 1);
        for (int i = 0; i < bases.Length; i++) {
            var at = bases[i];
            var landing = i == bases.Length - 1 ? summit : bases[i + 1];
            Require(LandClaims.Starting.Bounds.Encloses(new Rect2(at.Min(landing) - Vector2.One * 1.8f, (at - landing).Abs() + Vector2.One * 3.6f)),
                "the whole stair segment should fit within the starting claim");
            var site = Mark(world, at, headings[i]);
            Carve(world, site);
            Require(world.MountainStairs.BuildSteps(site), "the steps should build from the preceding landing");
            WalkPlayerTo(world, landing);
        }
        Require(Mathf.IsEqualApprox(world.WalkingHeight(world.Player), 6.6f), "the summit entrance should meet the third landing");
        Drop(world, "steel_pick");
        WalkPlayerTo(world, craterFloor);
        var deposits = world.Things.Where(t => World.ResourceItem(t) == "sulfur").ToArray();
        Require(deposits.Length == 2, "the starting crater should contain two Sulfur deposits");
        foreach (var deposit in deposits) {
            Require(LandClaims.At(deposit.Pos) == LandClaims.Starting, "the Sulfur deposits should stand in the starting claim");
            WalkPlayerTo(world, deposit.Pos);
            Require(world.GatherBlock(deposit) == null, "the player should be able to gather Sulfur by hand");
            for (int i = 0; i < 12 && deposit.Remaining > 0; i++) world.Gather(deposit, 3);
            world.ResetGather();
            Require(deposit.Remaining == 0 && world.GatherBlock(deposit) != null, "the Sulfur deposit should stay depleted when worked down");
        }
        var worker = AddWorker(world, approach);
        string barrel = StockVessel(world, worker.Bag, Barrel.Item, Water.Liquid, Barrel.Capacity);
        foreach (var at in bases.Skip(1).Append(summit).Append(craterFloor).Append(deposits[0].Pos)) WalkLoadedWorkerTo(world, worker, at);
        foreach (var at in new[] { craterFloor, summit, bases[2], bases[1], approach }) WalkLoadedWorkerTo(world, worker, at);
        Require(Vessels.LitersIn(worker.Bag.Object(barrel)) == Barrel.Capacity, "the worker should keep their load in both directions");
        WalkPlayerTo(world, craterFloor);
        WalkPlayerTo(world, summit);
        foreach (var at in bases.Reverse().Append(approach)) WalkPlayerTo(world, at);
        const int collected = 24;
        Require(world.Backpack["sulfur"] == collected, "the player should return with both deposits' Sulfur");
        var loaded = new World(data, generate: false);
        loaded.Deserialize(world.Serialize());
        Require(loaded.Backpack["sulfur"] == collected && loaded.Things.Where(t => World.ResourceItem(t) == "sulfur").Count(t => t.Remaining == 0) == 2,
            "saving and loading should keep the carried Sulfur and leave both deposits depleted");
        Require(loaded.CanStand(summit), "the loaded settlement should still have its route to the crater");
    }
}
