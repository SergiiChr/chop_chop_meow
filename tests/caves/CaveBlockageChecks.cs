using System.Linq;
using ChopChopMeow;
using static Checks;
using static SetupSteps;
using static WorkerSteps;
using static WorldSteps;

/// <summary>Mining the shared stone deposit that closes the far cave exit.</summary>
public static class CaveBlockageChecks {
    public static void Run(GameData data) {
        Test(CheckTheDepositNeedsAPickaxeAndYieldsExactlyOneHundredStone, data);
        Test(CheckMiningAndClearingComeBackFromASave, data);
        Test(CheckWorkersCannotBeAssignedToTheDeposit, data);
        Test(CheckAFullBackpackLeavesTheDepositIntact, data);
        Test(CheckTwoPlayersShareTheLastStone, data);
    }

    private static void CheckAFullBackpackLeavesTheDepositIntact(GameData data) {
        var world = EmptyWorld(data);
        var stone = world.Add(ThingKind.Stone, ValleyCaves.Ground(CaveBlockage.At), 100);
        stone.CaveFloor = CaveBlockage.At.Y;
        PutInCave(world, CaveBlockage.At);
        Give(world, "steel_pick", 1);
        Give(world, "wood", 24 * 64);
        Require(world.Backpack.Room("stone") == 0, "the backpack fixture must have no room for stone");
        world.Gather(stone, 3);
        Require(stone.Remaining == 100 && world.Caves.ExitBlocked,
            "mining with a full backpack must leave every stone blocking the exit");
    }

    private static void CheckTwoPlayersShareTheLastStone(GameData data) {
        var (world, guest, _) = Hosted(data);
        var stone = world.Add(ThingKind.Stone, ValleyCaves.Ground(CaveBlockage.At), 1);
        stone.CaveFloor = CaveBlockage.At.Y;
        PutInCave(world, CaveBlockage.At);
        Give(world, "steel_pick", 1);
        world.As(guest, () => {
            PutInCave(world, CaveBlockage.At);
            Give(world, "steel_pick", 1);
            world.Gather(stone, .5f);
        });
        world.Gather(stone, 3);
        world.As(guest, () => world.Gather(stone, 3));
        Require(stone.Remaining == 0 && world.Backpack["stone"] + guest.Backpack["stone"] == 1,
            "two people mining the same last stone must receive only that one stone between them");
        Require(world.Caves.ExitBlocked, "the last shared stone must still play its final collapse");
        world.Tick(1.5f);
        world.As(guest, () => Require(!world.Caves.ExitBlocked, "the cleared exit must open for the guest too"));
    }

    private static void CheckWorkersCannotBeAssignedToTheDeposit(GameData data) {
        var world = new World(data);
        var stone = world.Things.Single(CaveBlockage.Is);
        var worker = AddWorker(world, stone.Pos);
        world.Assign(worker, stone);
        world.SetDuty(worker, stone, JobKind.Gather, true);
        Require(worker.Jobs.Count == 0 && stone.Remaining == 100,
            "neither assignment control may give a worker the underground deposit");
    }

    private static void CheckTheDepositNeedsAPickaxeAndYieldsExactlyOneHundredStone(GameData data) {
        var world = new World(data);
        var stone = world.Things.Single(CaveBlockage.Is);
        PutInCave(world, CaveBlockage.At);
        world.Gather(stone, 3);
        Require(stone.Remaining == 100 && world.Caves.ExitBlocked, "bare hands must leave the full deposit blocking the exit");
        Give(world, "steel_pick", 1);
        for (int i = 0; i < 100; i++) world.Gather(stone, 3);
        Require(stone.Remaining == 0 && world.Backpack["stone"] == 100, "mining must yield exactly 100 stone");
        Require(world.Caves.ExitBlocked, "the exit must stay closed while the final stones fall");
        world.Tick(1.5f);
        Require(!world.Caves.ExitBlocked, "the exit must open after the final stones have fallen");
    }

    private static void CheckMiningAndClearingComeBackFromASave(GameData data) {
        var world = new World(data);
        var stone = world.Things.Single(CaveBlockage.Is);
        PutInCave(world, CaveBlockage.At);
        Give(world, "steel_pick", 1);
        world.Gather(stone, 3);
        string saved = world.Serialize();
        world.Gather(stone, 3);
        var loaded = new World(data, false);
        loaded.Deserialize(saved);
        Require(loaded.Things.Single(CaveBlockage.Is).Remaining == 96 && loaded.Caves.ExitBlocked,
            "a save must restore the deposit's shared mining progress");
        stone = loaded.Things.Single(CaveBlockage.Is);
        for (int i = 0; i < 24; i++) loaded.Gather(stone, 3);
        loaded.Tick(1.5f);
        saved = loaded.Serialize();
        stone.Remaining = 1;
        loaded.Deserialize(saved);
        Require(!loaded.Caves.ExitBlocked, "a cleared exit must stay open after loading");
    }
}
