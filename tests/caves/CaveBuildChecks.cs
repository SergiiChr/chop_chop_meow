using System;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;
using static WorkerSteps;

/// <summary>Checks of building in the caves: what goes up where, how a player gets round it, and that workers leave it alone.</summary>
public static class CaveBuildChecks {
    public static void Run(GameData data) {
        Test(CheckStandAloneBuildingsGoUpWhereOneCanStand, data);
        Test(CheckWhatNeedsTheValleyDoesNotGoUpUnderground, data);
        Test(CheckNothingGoesUpUnderALowCeiling, data);
        Test(CheckAPlayerWalksRoundWhatStandsInTheCaves, data);
        Test(CheckWorkersLeaveWhatStandsInTheCavesAlone, data);
        Test(CheckABuildingInTheCavesComesBackFromASave, data);
        Test(CheckWhatDoesNotFitFromABuildingTakenDownLiesOnTheCaveFloor, data);
    }

    private static void CheckWhatDoesNotFitFromABuildingTakenDownLiesOnTheCaveFloor(GameData data) {
        var world = InTheRoom(data);
        var chest = world.Construction.Build(ThingKind.Chest, RoomSpot)!;
        Give(world, "stone", 24 * 64);
        Give(world, "wood", world.Backpack.Room("wood"));
        Require(world.Backpack.Room("wood") == 0, "the fixture should fill the backpack");
        Require(world.Construction.Dismantle(chest), "the player should take down a chest beside them in the caves");
        var box = world.Things.Single(t => t.Kind == ThingKind.Grave);
        Require(box.CaveFloor is float floor && Math.Abs(floor - chest.CaveFloor!.Value) < .2f && world.Near(box),
            $"the wood that does not fit should wait in a recovery box on the cave floor where the chest stood, in reach, but lies at {box.CaveFloor}");
    }

    /// <summary>The campfire room's floor a few steps from its middle, clear of the old campfire.</summary>
    private static Vector2 RoomSpot => ValleyCaves.Ground(ValleyCaves.Campfire) + new Vector2(2, 0).Round();

    /// <summary>A player in the campfire room with what every building there costs.</summary>
    private static World InTheRoom(GameData data) {
        var world = EmptyWorld(data);
        PutInCave(world, ValleyCaves.Campfire + new Vector3(0, 0, 1.2f));
        foreach (var plan in data.Buildings.Values)
            foreach (var (item, amount) in plan.Cost) Give(world, item, amount);
        world.Tick(.05f);
        return world;
    }

    private static void CheckStandAloneBuildingsGoUpWhereOneCanStand(GameData data) {
        foreach (var kind in (ReadOnlySpan<ThingKind>)[ThingKind.Chest, ThingKind.Campfire, ThingKind.StrawBed, ThingKind.Furnace, ThingKind.Reinforced,
            ThingKind.Anvil, ThingKind.Bench, ThingKind.Toolstation, ThingKind.Cooktable, ThingKind.Cannery, ThingKind.Packer]) {
            var world = InTheRoom(data);
            var built = world.Construction.Build(kind, RoomSpot);
            Require(built is { CaveFloor: not null }, $"a {data.Name(kind)} should go up on the campfire room's floor, but: {world.Construction.PlacementBlock(kind, RoomSpot)}");
            Require(world.Near(built), $"the player should reach the {data.Name(kind)} they built beside them");
        }
        var carrying = InTheRoom(data);
        Give(carrying, "crate", 1);
        Require(carrying.PlaceCrate("crate", RoomSpot) is { CaveFloor: not null }, "a crate should be put down on the campfire room's floor");
    }

    private static void CheckWhatNeedsTheValleyDoesNotGoUpUnderground(GameData data) {
        foreach (var kind in (ReadOnlySpan<ThingKind>)[ThingKind.Hut, ThingKind.Mine, ThingKind.Pile, ThingKind.Farm, ThingKind.SteelPiping,
            ThingKind.Pump, ThingKind.GravelPath, ThingKind.Signpost]) {
            var world = InTheRoom(data);
            int things = world.Things.Count;
            Require(world.Construction.Build(kind, RoomSpot) == null && world.Things.Count == things && world.Construction.PlacementBlock(kind, RoomSpot) == Caves.NotBelow,
                $"a {data.Name(kind)} should be refused underground with \"{Caves.NotBelow}\", but: {world.Construction.PlacementBlock(kind, RoomSpot)}");
        }
    }

    private static void CheckNothingGoesUpUnderALowCeiling(GameData data) {
        var world = InTheRoom(data);
        // Eight metres along the low way in from X1.
        var low = ValleyCaves.Map.Tunnels[0].At(8);
        PutInCave(world, ValleyCaves.Map.Tunnels[0].At(6));
        world.Tick(.05f);
        Require(world.Caves.Stance == CaveStance.Bent, "the way in from X1 should be low");
        Require(world.Construction.PlacementBlock(ThingKind.Chest, ValleyCaves.Ground(low)) == Caves.NoRoomBelow,
            $"a chest should be refused where one cannot stand upright, but: {world.Construction.PlacementBlock(ThingKind.Chest, ValleyCaves.Ground(low))}");
    }

    private static void CheckAPlayerWalksRoundWhatStandsInTheCaves(GameData data) {
        var world = InTheRoom(data);
        var chest = world.Construction.Build(ThingKind.Chest, RoomSpot)!;
        // Straight at the chest from the far side of it and on: the player ends up past it without ever standing in it.
        var from = chest.Pos + new Vector2(0, 2.5f);
        PutInCave(world, new Vector3(from.X, ValleyCaves.Campfire.Y, from.Y));
        for (int step = 0; step < 200; step++) {
            world.MovePlayer(new Vector2(.01f, -1).Normalized() * .04f);
            world.Tick(.02f);
            Require(world.Player.DistanceTo(chest.Pos) >= World.Footprint(ThingKind.Chest), $"the player should not walk into a chest in the caves, but stands {world.Player.DistanceTo(chest.Pos):0.00} m from its middle");
        }
        Require(world.Player.Y < chest.Pos.Y - .5f, $"the player should slide round the chest and on, but stopped at {world.Player} before the chest at {chest.Pos}");
    }

    private static void CheckWorkersLeaveWhatStandsInTheCavesAlone(GameData data) {
        var world = InTheRoom(data);
        var below = TakeEverything(world, world.Construction.Build(ThingKind.Chest, RoomSpot)!);
        below.Inventory.Add("steel_parts", 100); below.Inventory.Add("wood_parts", 100);
        var bench = Bench(world, new Vector2(10, 10), "steel_pick");
        var worker = Staff(world, bench, JobKind.Haul);
        Work(world, 120);
        Require(bench.Inventory["steel_parts"] == 0 && below.Inventory["steel_parts"] == 100, "a hauler should not fetch from a chest in the caves");
        Require(world.CanStand(worker.Pos), $"a worker should stay in the valley, but stands at {worker.Pos}");
        var said = Told(world);
        world.Assign(worker, below);
        Require(said.Contains(World.WorkersStayAbove) && worker.Assignment != below.Id, "a worker should not be assigned to what stands in the caves");
        var above = TakeEverything(world, world.Add(ThingKind.Chest, new Vector2(13, 10)));
        above.Inventory.Add("steel_parts", 100); above.Inventory.Add("wood_parts", 100);
        world.Assign(worker, bench);
        Work(world, 300, () => bench.Inventory["steel_parts"] == 64);
        Require(bench.Inventory["steel_parts"] == 64 && below.Inventory["steel_parts"] == 100, "a hauler should fetch from the chest in the valley and leave the one in the caves alone");
    }

    private static void CheckABuildingInTheCavesComesBackFromASave(GameData data) {
        var world = InTheRoom(data);
        var chest = world.Construction.Build(ThingKind.Chest, RoomSpot)!;
        chest.Inventory.Add("wood", 7);
        var loaded = new World(data);
        loaded.Deserialize(world.Serialize());
        Require(loaded.Find(chest.Id) is { Kind: ThingKind.Chest, CaveFloor: not null } back && back.Inventory["wood"] == 7, "a chest built in the caves should come back from a save with what it held");
    }
}
