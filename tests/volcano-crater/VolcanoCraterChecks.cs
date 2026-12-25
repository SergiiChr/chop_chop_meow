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
        Test(CheckThreeTraversesClimbTheValleyFace);
        Test(CheckTheUnworkedMountainHasNoStairShelf);
        Test(CheckPlayersReachTheVolcanoCraterAndBringSulfurBack, data, slow: true);
    }

    private static void CheckThreeTraversesClimbTheValleyFace() {
        float traverse = 0;
        int turns = 0;
        foreach (var segment in VolcanoCrater.Approach) {
            var at = segment.Base;
            var landing = segment.Landing;
            Require(Terrain.Across(landing) > Terrain.Across(VolcanoCrater.Center), "the stairs should stay on the valley side of the summit");
            float across = Terrain.Along(landing - at);
            if (Mathf.Abs(across) > .1f) {
                if (across * traverse < 0) {
                    Require(Mathf.Abs(traverse) > 30, "each switchback should cross the face before turning");
                    traverse = 0;
                    turns++;
                }
                traverse += across;
            }
            Require(LandClaims.Starting.Bounds.Encloses(new Rect2(at.Min(landing) - Vector2.One * 1.8f, (at - landing).Abs() + Vector2.One * 3.6f)),
                "the whole stair segment should fit within the starting claim");
        }
        Require(turns == 2 && traverse < -25, "three traverses should zigzag up the same face to the crater");
    }

    private static void CheckModels(World world) {
        foreach (var site in world.ThingsOf(ThingKind.MountainStairs)) {
            var prop = new MountainStairProp(site);
            prop.Show(site.MountainStairStage);
            int triangles = ModelSteps.Triangles(prop.Root, visibleOnly: true);
            prop.Root.Free();
            Require(triangles is > 0 and <= 2500, $"a stair segment at {site.Pos} should fit the building triangle ceiling, got {triangles}");
        }
        foreach (var deposit in world.ThingsOf(ThingKind.SulfurDeposit)) {
            var prop = new SulfurDepositProp(deposit);
            int triangles = ModelSteps.Triangles(prop.Root, visibleOnly: true);
            prop.Root.Free();
            Require(triangles is > 0 and <= 3000, $"a full Sulfur deposit should fit the deposit triangle ceiling, got {triangles}");
        }
    }

    private static void CheckTheUnworkedMountainHasNoStairShelf() {
        // One cross section of each traverse, from the mountainside to the exposed edge.
        foreach (var index in new[] { 6, 14, 23 }) {
            var flight = VolcanoCrater.Approach[index];
            var at = flight.At(3.5f);
            float above = ValleyGround.CliffHeight(at - Terrain.Sideways * 2);
            float below = ValleyGround.CliffHeight(at + Terrain.Sideways * 2);
            Require(above > below + 2, $"the rock at {at} should slope across the unworked face, got {above - below} m");
        }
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
        var route = VolcanoCrater.Approach;
        var approach = new Vector2(79, 142);
        var summit = route[^1].Landing;
        var craterFloor = VolcanoCrater.Center;
        Require(approach.DistanceTo(Cliff.Of(ThingKind.Coal).MineSpot) is > 10 and < 20, "the first flight should be in the western foothills clear of the coal mine");
        Require(!world.CanStand(summit - route[^1].Up), "the slope below the crater should need a completed route from the valley");
        world.Player = approach;
        Give(world, "steel_pick", 1);
        Give(world, "wood_hammer", 1);
        foreach (var segment in route) {
            var site = Mark(world, segment.Base, segment.Rotation);
            Carve(world, site);
            SupplyAndFit(world, site);
            WalkPlayerTo(world, segment.Landing);
        }
        CheckModels(world);
        Require(world.WalkingHeight(world.Player) > 52, "the rim entrance should stand above the surrounding mountain range");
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
        WalkLoadedWorkerTo(world, worker, deposits[0].Pos, frames: 16000);
        WalkLoadedWorkerTo(world, worker, approach, frames: 16000);
        Require(Vessels.LitersIn(worker.Bag.Object(barrel)) == Barrel.Capacity, "the worker should keep their load in both directions");
        WalkPlayerTo(world, craterFloor);
        WalkPlayerTo(world, summit);
        for (int i = route.Length - 1; i >= 0; i--) WalkPlayerTo(world, route[i].Base);
        WalkPlayerTo(world, approach);
        const int collected = 24;
        Require(world.Backpack["sulfur"] == collected, "the player should return with both deposits' Sulfur");
        var wall = deposits[0].Pos;
        var loaded = new World(data, generate: false);
        loaded.Deserialize(world.Serialize());
        Require(loaded.Backpack["sulfur"] == collected && loaded.Things.Where(t => World.ResourceItem(t) == "sulfur").Count(t => t.Remaining == 0) == 2,
            "saving and loading should keep the carried Sulfur and leave both deposits depleted");
        Require(loaded.CanStand(summit), "the loaded settlement should still have its route to the crater");
        Require(loaded.Find(deposits[0].Id)?.Pos == wall, "the deposit should keep its position on the crater wall");
    }
}
