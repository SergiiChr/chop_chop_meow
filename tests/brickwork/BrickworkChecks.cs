using ChopChopMeow;
using Godot;
using static BrickworkSteps;
using static Checks;
using static SetupSteps;
using static WorldSteps;
using static WorkerSteps;

internal static class BrickworkChecks {
    public static void Run(GameData data) {
        Test(CheckOneStoneMakesTwoBricksAndOneGravel, data);
        Test(CheckBrickCuttingRequiresASteelChiselAndABench, data);
        Test(CheckTheBatchWaitsForGravelRoom, data);
        Test(CheckTheBatchWaitsForBrickRoom, data);
        Test(CheckTheBatchNeedsAnEmptySlotForEachNewProduct, data);
        Test(CheckChangingRecipesReturnsBothProducts, data);
        Test(CheckAWorkerCanCutStoneWithoutThePlayer, data);
        Test(CheckHaulerClearsBothProductsFromTheBench, data);
    }

    private static void CheckOneStoneMakesTwoBricksAndOneGravel(GameData data) {
        var world = EmptyWorld(data);
        var bench = BrickworkBench(world, "steel_chisel");
        SafeTick(world, 8);
        Require(bench.Inventory["stone_brick"] == 2 && bench.Inventory["gravel"] == 1 && bench.Inventory["stone"] == 0,
            "Cutting one stone should add two bricks and one gravel to their own slots.");
    }

    private static void CheckBrickCuttingRequiresASteelChiselAndABench(GameData data) {
        var world = EmptyWorld(data);
        var bench = BrickworkBench(world, "stone_chisel");
        SafeTick(world, 12);
        Require(bench.Inventory["stone_brick"] == 0 && bench.Inventory["gravel"] == 0, "A stone chisel should not dress stone at the bench.");
        Give(world, "steel_chisel"); Give(world, "stone");
        Require(!world.Craft("stone_brick"), "Cutting stone bricks should not be possible away from the bench.");
        Require(world.Backpack["stone"] == 1, "An unavailable hand recipe should leave its stone in the backpack.");
    }

    private static void CheckTheBatchWaitsForGravelRoom(GameData data) {
        var world = EmptyWorld(data);
        var bench = BrickworkBench(world, "steel_chisel");
        bench.Inventory.Add("gravel", 64);
        SafeTick(world, 8);
        Require(bench.Processing && bench.Inventory["stone_brick"] == 0 && bench.Inventory["gravel"] == 64,
            "The bench should hold the whole finished batch when the gravel slot is full.");
        world.Transfer(bench.Inventory, world.Backpack, "gravel", 1);
        SafeTick(world, 1);
        Require(!bench.Processing && bench.Inventory["stone_brick"] == 2 && bench.Inventory["gravel"] == 64,
            "Taking one gravel should let both products land, once.");
    }

    private static void CheckTheBatchWaitsForBrickRoom(GameData data) {
        var world = EmptyWorld(data);
        var bench = BrickworkBench(world, "steel_chisel");
        bench.Inventory.Add("stone_brick", 63);
        SafeTick(world, 8);
        Require(bench.Processing && bench.Inventory["stone_brick"] == 63 && bench.Inventory["gravel"] == 0,
            "The bench should hold the whole finished batch when its brick slot can take only one.");
        world.Transfer(bench.Inventory, world.Backpack, "stone_brick", 1);
        SafeTick(world, 1);
        Require(!bench.Processing && bench.Inventory["stone_brick"] == 64 && bench.Inventory["gravel"] == 1,
            "Freeing room for two bricks should let both products land, once.");
    }

    private static void CheckTheBatchNeedsAnEmptySlotForEachNewProduct(GameData data) {
        var world = EmptyWorld(data);
        var bench = BrickworkBench(world, "steel_chisel");
        bench.Inventory.Slots = 1;
        SafeTick(world, 8);
        Require(bench.Processing && bench.Inventory.Count == 0, "One empty slot should not take two different products.");
        bench.Inventory.Slots = 2;
        SafeTick(world, 1);
        Require(!bench.Processing && bench.Inventory["stone_brick"] == 2 && bench.Inventory["gravel"] == 1,
            "Two empty slots should take both finished products.");
    }

    private static void CheckAWorkerCanCutStoneWithoutThePlayer(GameData data) {
        var world = EmptyWorld(data);
        var bench = BrickworkBench(world, "steel_chisel");
        world.Player = bench.Pos + new Vector2(3, 0);
        Staff(world, bench, JobKind.Produce);
        SafeTick(world, 20);
        Require(bench.Inventory["stone_brick"] == 2 && bench.Inventory["gravel"] == 1,
            "A worker should cut the stone with the steel chisel slotted even when the player is out of reach.");
    }

    private static void CheckHaulerClearsBothProductsFromTheBench(GameData data) {
        var world = EmptyWorld(data);
        var bench = BrickworkBench(world, "steel_chisel");
        SafeTick(world, 8);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, bench.Pos + new Vector2(3, 0)));
        Staff(world, bench, JobKind.Haul);
        SafeTick(world, 30);
        Require(chest.Inventory["stone_brick"] == 2 && chest.Inventory["gravel"] == 1 && bench.Inventory.Count == 0,
            "A bench hauler should carry both brickwork products to input-enabled storage.");
    }

    private static void CheckChangingRecipesReturnsBothProducts(GameData data) {
        var world = EmptyWorld(data);
        var bench = BrickworkBench(world, "steel_chisel");
        SafeTick(world, 8);
        world.QueueBatch(bench, "gravel");
        Require(world.Backpack["gravel"] == 1 && world.Backpack["stone_brick"] == 2 && bench.Inventory.Count == 0,
            "Turning the bench to Crush rocks should return both old products, even though the next recipe also makes gravel.");
    }
}
