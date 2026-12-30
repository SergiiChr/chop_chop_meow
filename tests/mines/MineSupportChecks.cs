using System.Collections.Generic;
using System.Linq;
using ChopChopMeow;
using static Checks;
using static MineOreSteps;
using static SetupSteps;
using static WorldSteps;

internal static class MineSupportChecks {
    public static void Run(GameData data) {
        Test(CheckWorkersFetchSupportsAndStopAtTheSteelGoal, data);
        Test(CheckAnAvailableMinerCanFitASupportWhenItsCarrierStrikes, data);
        Test(CheckTimberAndUnsupportedSectionsReportTheirOwnRisk, data);
        Test(CheckWorkersInsideEitherUnsafeSettingEarnDoubleAtDawn, data);
        Test(CheckAnUnpaidUnsafeWageBecomesTheFullStrikeDebt, data);
    }

    private static void CheckWorkersFetchSupportsAndStopAtTheSteelGoal(GameData data) {
        var world = FundedWorld(data);
        var mine = OpenIronMine(world);
        var passage = new MinePassage(mine);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, passage.At(-3.5f, 2.5f)));
        var worker = AddWorker(world, passage.Door);
        worker.Tool = "steel_pick";
        world.SetDuty(worker, mine, JobKind.Mine, true);
        Work(world, 30, () => worker.Status == MineSupports.NeedsTimber);
        Require(new MinePassage(mine).OpenLength == 5 && worker.Status == MineSupports.NeedsTimber,
            "the crew must start safely and stop at 5 m with Supply empty");
        Require(world.Goals.Status(GoalId.SteelSupports) == GoalStatus.Hidden, "the first timber stop must not reveal the steel goal");
        Give(world, "stone", 1);
        Require(world.Transfer(world.Backpack, mine.Inventory, "stone", 1) == 0 && mine.Inventory["stone"] == 0,
            "generic inventory moves must respect the open mine's dedicated Supply slot");
        Give(world, "wood", 1);
        Require(world.Mines.Supply(mine, "wood", 1) == 1, "the player must be able to stock Supply by hand");
        Work(world, 12, () => worker.Bag["wood"] == 1);
        Require(worker.Bag["wood"] == 1 && mine.Inventory["wood"] == 0, "the worker must collect the wood from Supply before fitting");
        chest.Inventory.Add("wood", 2);
        var hauler = AddWorker(world, chest.Pos);
        world.SetDuty(hauler, mine, JobKind.Haul, true);
        Work(world, 200, () => new MinePassage(mine).OpenLength >= 20);
        Require(new MinePassage(mine).OpenLength == 20 && chest.Inventory["wood"] == 0 && mine.MineTimberSupports == 0b111,
            $"the crew must fit at 5, 10 and 15 m using hauled wood, then reach 20 m. {worker.Status} / {hauler.Status}");
        Work(world, 8);
        Require(new MinePassage(mine).OpenLength == 20 && world.Mines.SupportBlock(mine) == MineSupports.NeedsSteel,
            "work safely must stop at the timber limit");
        Require(world.Goals.Status(GoalId.SteelSupports) == GoalStatus.Active &&
            world.Goals.Status(GoalId.Metalworking) == GoalStatus.Active, "the steel-support goal and book must appear together");
        Give(world, "wood", 1);
        Require(world.Mines.Supply(mine, "wood", 1) == 1, "Supply can take timber for digging past the timber limit");
        var sections = new List<MineSection>();
        world.Mines.SectionOpened += (_, section) => sections.Add(section);
        world.Mines.SetSafety(mine, MineSafety.DigPastTimberLimit);
        Work(world, 40, () => new MinePassage(mine).OpenLength > 20);
        Require(sections.SequenceEqual([new MineSection(20, .05f)]) && mine.MineTimberSupports == 0b1111,
            "digging past 20 m must fit timber at the next support point and give the new section one 5% chance");
        Give(world, "wood", 1);
        Require(world.Mines.Supply(mine, "wood", 1) == 1, "Supply should hold Wood for the remaining support");
        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        Require(loaded.Find(mine.Id) is { MineTimberSupports: 0b1111, MineSafety: MineSafety.DigPastTimberLimit } restored &&
            restored.Inventory["wood"] == 1, "loading must keep timber supports, Supply and the setting used to advance past the limit");
    }

    private static void CheckAnAvailableMinerCanFitASupportWhenItsCarrierStrikes(GameData data) {
        var world = FundedWorld(data);
        var mine = OpenIronMine(world);
        var carrier = AddWorker(world, Mines.Door(mine));
        carrier.Tool = "steel_pick";
        world.SetDuty(carrier, mine, JobKind.Mine, true);
        Give(world, "wood", 2);
        Require(world.Mines.Supply(mine, "wood", 2) == 2, "Supply must have enough Wood for both miners");
        Work(world, 40, () => carrier.Bag["wood"] == 1);
        Require(carrier.Bag["wood"] == 1 && mine.Inventory["wood"] == 1,
            "the first miner must be carrying a support with another still in Supply");
        carrier.WageDebt = carrier.Wage;
        var miner = AddWorker(world, Mines.Door(mine));
        miner.Tool = "steel_pick";
        world.SetDuty(miner, mine, JobKind.Mine, true);
        Work(world, 20, () => new MinePassage(mine).OpenLength > 5);
        Require(new MinePassage(mine).OpenLength > 5 && carrier.Bag["wood"] == 1 && mine.Inventory["wood"] == 0,
            "the available miner must fit the next support from Supply and advance while the original carrier is on strike");
    }

    private static void CheckTimberAndUnsupportedSectionsReportTheirOwnRisk(GameData data) {
        var world = FundedWorld(data);
        var mine = OpenIronMine(world);
        Give(world, "steel_pick");
        world.Mines.SetSafety(mine, MineSafety.DigPastTimberLimit);
        for (int i = 0; i < 8; i++) ExcavateLayer(world, mine);
        Require(world.Mines.SupportBlock(mine) == MineSupports.NeedsTimber, "digging past the timber limit still requires timber");
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        var risks = new List<MineSection>();
        world.Mines.SectionOpened += (_, section) => risks.Add(section);
        for (int i = 0; i < 22; i++) ExcavateLayer(world, mine);
        Require(risks.SequenceEqual([new MineSection(5, .30f), new MineSection(10, .30f)]) && mine.MineTimberSupports == 0,
            "the unsupported setting must report 30% once per section and install no timber");
        string saved = world.Serialize();
        world.Mines.SetSafety(mine, MineSafety.WorkSafely);
        Require(world.Mines.SupportBlock(mine) == MineSupports.NeedsTimber, "returning to Work safely must stop at earlier missing supports");
        world.Deserialize(saved);
        mine = world.Find(mine.Id)!;
        Require(mine.MineSafety == MineSafety.DigWithoutSupports, "loading must restore the saved safety setting");
        risks.Clear();
        ExcavateLayer(world, mine);
        Require(risks.Count == 0, "resuming a partly excavated section must not issue a second risk");
    }

    private static void CheckWorkersInsideEitherUnsafeSettingEarnDoubleAtDawn(GameData data) {
        var world = FundedWorld(data);
        var post = world.Add(ThingKind.Signpost, ByTheSea);
        world.Player = post.Pos;
        var first = world.Hire(post, WorkerTier.Skilled)!;
        var second = world.Hire(post, WorkerTier.Motivated)!;
        var outside = world.Hire(post, WorkerTier.Base)!;
        // A worker from an earlier hire keeps the rate on their contract.
        second.Wage = 27;
        post.Wages!.Add(Inventory.Coins, 40);
        var mine = OpenIronMine(world);
        var passage = new MinePassage(mine);
        first.Passage = second.Passage = outside.Passage = Passage.None;
        first.Pos = passage.At(1);
        second.Pos = passage.At(-2);
        outside.Pos = passage.At(-3);
        world.Mines.SetSafety(mine, MineSafety.DigPastTimberLimit);
        first.Pos = passage.At(-4);
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        second.Pos = passage.At(1);
        Work(world, .25f);
        world.Mines.SetSafety(mine, MineSafety.WorkSafely);
        Require(first.WageDue == 100 && second.WageDue == 54 && outside.WageDue == 18,
            "both unsafe settings must double the whole wage for any worker inside, with no premium outside");
        int due = world.DailyWages;
        int coins = world.Coins;
        string saved = world.Serialize();
        world.PayWages();
        world.Deserialize(saved);
        Require(world.DailyWages == due, "loading must restore the whole day's premium even after Work safely is restored");
        RunUntilDawn(world);
        Require(world.WageCoins == 0 && world.Coins == coins - (due - 40) && world.Profits[^1] == -due && world.DailyWages == 95,
            "at dawn, charge the premium once from the bank then the backpack, and count it in the day's profit");
    }

    private static void CheckAnUnpaidUnsafeWageBecomesTheFullStrikeDebt(GameData data) {
        var world = EmptyWorld(data);
        var mine = OpenIronMine(world);
        var worker = AddWorker(world, new MinePassage(mine).At(1));
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        world.Mines.SetSafety(mine, MineSafety.WorkSafely);
        world.PayWages();
        Require(worker.WageDebt == 2 * worker.Wage && worker.WageDue == worker.Wage,
            "a worker who is unpaid at dawn must strike for twice their full wage after unsafe work");
        world.PayWages();
        Require(worker.WageDebt == 2 * worker.Wage, "the strike must stop further charges");
    }
}
