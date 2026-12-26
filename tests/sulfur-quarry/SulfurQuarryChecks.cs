using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static SulfurQuarrySteps;
using static WorldSteps;

internal static class SulfurQuarryChecks {
    internal static void Run(GameData data) {
        Test(CheckTheQuarryNeedsAnOpenSiteAndAnEquippedCrew, data);
        Test(CheckTheCrewBringsRepeatedLoadsDownTheStairsAfterReloading, data, slow: true);
        Test(CheckAHaulerTakesSulfurBeforeTheQuarryOutputFills, data);
        Test(CheckSteadyQuarryWorkAllocatesNothing, data);
    }

    private static void CheckTheQuarryNeedsAnOpenSiteAndAnEquippedCrew(GameData data) {
        var world = EmptyWorld(data);
        Require(world.Construction.Build(ThingKind.SulfurQuarry, Terrain.Spawn + new Vector2(2, 0)) == null,
            "the quarry should be refused on the valley floor");
        world.Player = CraterFloor + Vector2.Right * 2;
        var quarry = BuildQuarry(world);
        Require(world.Construction.Build(ThingKind.SulfurQuarry, CraterFloor + Vector2.Up * 2) == null,
            "the crater should have room for one quarry plan");
        var workers = Enumerable.Range(0, 4).Select(i => AddWorker(world, world.Player + Vector2.Right * (.3f * i))).ToArray();
        foreach (var worker in workers) world.SetDuty(worker, quarry, JobKind.Mine, true);
        Require(workers.Count(w => World.HasDuty(w, quarry.Id, JobKind.Mine)) == 3 && !World.HasDuty(workers[^1], quarry.Id, JobKind.Mine),
            "the quarry should have three mining positions");
        RunUntil(world, world.Time + 4);
        Require(quarry.Output![SulfurDeposit.Item] == 0, "an untooled crew should produce no Sulfur");
    }

    private static void CheckTheCrewBringsRepeatedLoadsDownTheStairsAfterReloading(GameData data) {
        var world = new World(data);
        BuildCraterStairs(world);
        // Leave enough daylight for the same worker to make two round trips.
        SkipClock(world, 12 - world.Time);
        var quarry = BuildQuarry(world);
        Vector2 valley = VolcanoCrater.StairFoot + Vector2.Right * 3;
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, valley));
        var miner = AddWorker(world, valley);
        miner.Tool = "steel_pick";
        world.SetDuty(miner, quarry, JobKind.Mine, true);
        world.Player = valley + Vector2.Right;
        RunUntilSulfur(world, miner, w => w.Bag[SulfurDeposit.Item] == 12, 210, "a miner should bring a full load out of the crater");
        Require(quarry.Output![SulfurDeposit.Item] == 0, "the picked-up Sulfur should leave the quarry output");

        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        var restoredMiner = loaded.Workers.Single();
        var restoredChest = loaded.Find(chest.Id)!;
        Require(loaded.Find(quarry.Id)?.Kind == ThingKind.SulfurQuarry && restoredMiner.Bag[SulfurDeposit.Item] == 12,
            "the quarry and the load in hand should both survive a save");
        RunUntilSulfur(loaded, restoredMiner, _ => restoredChest.Inventory[SulfurDeposit.Item] >= 24, 465,
            "the same miner should carry two full loads down the real stair route without spending any hand deposit");
        Require(restoredChest.Inventory[SulfurDeposit.Item] == 24, "storage should gain the two loads once each");
        Require(loaded.ThingsOf(ThingKind.SulfurDeposit).All(deposit => deposit.Remaining == SulfurDeposit.Stock),
            "working the quarry should leave both hand deposits full");
    }

    private static void CheckAHaulerTakesSulfurBeforeTheQuarryOutputFills(GameData data) {
        var world = EmptyWorld(data);
        world.Player = CraterFloor + Vector2.Right * 2;
        var quarry = BuildQuarry(world);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, CraterFloor + Vector2.Right * 3));
        var miner = AddWorker(world, CraterFloor + Vector2.Down * 1.6f);
        miner.Tool = "steel_pick";
        world.SetDuty(miner, quarry, JobKind.Mine, true);
        var hauler = AddWorker(world, chest.Pos + Vector2.Left * .7f);
        world.SetDuty(hauler, quarry, JobKind.Haul, true);
        RunUntilSulfur(world, hauler, _ => chest.Inventory[SulfurDeposit.Item] > 0, 8,
            "a Haul worker without a pickaxe should make the first delivery before the bin fills");
        Require(chest.Inventory[SulfurDeposit.Item] + quarry.Output![SulfurDeposit.Item] < 12
            && miner.Bag[SulfurDeposit.Item] == 0 && hauler.Tool == "", "the hauler should have brought out a partial stack with no mining tool");
    }

    private static void CheckSteadyQuarryWorkAllocatesNothing(GameData data) {
        var world = EmptyWorld(data);
        world.Player = CraterFloor + Vector2.Right * 2;
        var quarry = BuildQuarry(world);
        var miner = AddWorker(world, CraterFloor + Vector2.Down * 1.6f);
        miner.Tool = "steel_pick";
        world.SetDuty(miner, quarry, JobKind.Mine, true);
        RunUntilSulfur(world, miner, _ => quarry.Output![SulfurDeposit.Item] == 1, 6, "the miner should have worked one round");
        AllocationChecks.Check("tick: Sulfur quarry breaking and collecting", () => { world.Tick(1 / 60f); Nourished(world); });
        Require(quarry.Output![SulfurDeposit.Item] > 5, "more Sulfur should reach the bin during the measured ticks");
    }
}
