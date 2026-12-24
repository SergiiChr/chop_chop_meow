using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static MountainStairsSteps;
using static SetupSteps;
using static WorkerSteps;
using static WorldSteps;

internal static class VolcanoCraterChecks {
    internal static void Run(GameData data) {
        Test(CheckTheCraterReceivesMiddaySun, data);
        Test(CheckPlayersReachTheVolcanoCraterAndBringSulfurBack, data);
    }

    private static void CheckTheCraterReceivesMiddaySun(GameData data) {
        var world = new World(data);
        var shade = new TerrainShade(world);
        var sun = SkyLight.At(data.Sunset / 2, data.Sunset).Direction;
        foreach (var deposit in world.ThingsOf(ThingKind.SulfurDeposit)) {
            var at = deposit.Pos;
            var ray = new ShadeRay(new Vector3(at.X, world.WalkingHeight(at) + .25f, at.Y), sun);
            Require(!shade.Blocks(ray, badlands: false), $"the rock should let midday sunlight reach the Sulfur deposit at {at}");
        }
    }

    private static void CheckPlayersReachTheVolcanoCraterAndBringSulfurBack(GameData data) {
        var world = new World(data);
        Vector2[] bases = [new(78, 142), new(71.938f, 145.5f), new(66.988f, 150.450f)];
        float[] headings = [10 * MountainStairSegment.Turn, 9 * MountainStairSegment.Turn, 9 * MountainStairSegment.Turn];
        var approach = new Vector2(79, 142);
        var summit = new Vector2(62.038f, 155.399f);
        var craterFloor = new Vector2(56.5f, 161);
        Require(!world.CanStand(summit + Terrain.Sideways * .5f), "the slope below the crater should need a completed route from the valley");
        world.Player = approach;
        Give(world, "steel_pick", 1);
        Give(world, "wood_hammer", 1);
        for (int i = 0; i < bases.Length; i++) {
            var at = bases[i];
            var landing = i == bases.Length - 1 ? summit : bases[i + 1];
            Require(LandClaims.Starting.Bounds.Encloses(new Rect2(at.Min(landing) - Vector2.One * 1.8f, (at - landing).Abs() + Vector2.One * 3.6f)),
                "the whole stair segment should fit within the starting claim");
            var site = Mark(world, at, headings[i]);
            Carve(world, site);
            SupplyAndFit(world, site);
            WalkPlayerTo(world, landing);
        }
        Require(Mathf.IsEqualApprox(world.WalkingHeight(world.Player), 6.6f), "the summit entrance should meet the third landing");
        Drop(world, "steel_pick");
        WalkPlayerTo(world, craterFloor);
        Require(LandClaims.At(craterFloor) == LandClaims.Starting, "the summit should stand in the starting claim");
        var deposits = world.Things.Where(t => World.ResourceItem(t) == "sulfur").ToArray();
        Require(deposits.Length == 2, "the starting crater should contain two Sulfur deposits");
        foreach (var deposit in deposits) {
            Require(LandClaims.At(deposit.Pos) == LandClaims.Starting, "the Sulfur deposits should stand in the starting claim");
            var beyond = deposit.Pos + craterFloor.DirectionTo(deposit.Pos) * .7f;
            Require(!world.CanStand(beyond), "Sulfur should lie at the foot of the crater wall");
            WalkPlayerTo(world, deposit.Pos);
            Require(world.GatherBlock(deposit) == null, "the player should be able to gather Sulfur by hand");
            for (int i = 0; i < 12 && deposit.Remaining > 0; i++) world.Gather(deposit, 3);
            world.ResetGather();
            Require(deposit.Remaining == 0 && world.GatherBlock(deposit) != null, "the Sulfur deposit should stay depleted when worked down");
        }
        var worker = AddWorker(world, approach);
        string barrel = StockVessel(world, worker.Bag, Barrel.Item, Water.Liquid, Barrel.Capacity);
        WalkLoadedWorkerTo(world, worker, deposits[0].Pos, frames: 2600);
        WalkLoadedWorkerTo(world, worker, approach, frames: 2600);
        Require(Vessels.LitersIn(worker.Bag.Object(barrel)) == Barrel.Capacity, "the worker should keep their load in both directions");
        WalkPlayerTo(world, craterFloor);
        WalkPlayerTo(world, summit);
        foreach (var at in bases.Reverse().Append(approach)) WalkPlayerTo(world, at);
        const int collected = 24;
        Require(world.Backpack["sulfur"] == collected, "the player should return with both deposits' Sulfur");
        var wall = deposits[0].Pos;
        deposits[0].Pos = new Vector2(55, 158.5f);
        var loaded = new World(data, generate: false);
        loaded.Deserialize(world.Serialize());
        Require(loaded.Backpack["sulfur"] == collected && loaded.Things.Where(t => World.ResourceItem(t) == "sulfur").Count(t => t.Remaining == 0) == 2,
            "saving and loading should keep the carried Sulfur and leave both deposits depleted");
        Require(loaded.CanStand(summit), "the loaded settlement should still have its route to the crater");
        Require(loaded.Find(deposits[0].Id)?.Pos == wall, "an original floor deposit should move to the wall without changing its ID or stock");
    }
}
