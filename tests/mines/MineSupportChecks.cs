using System.Collections.Generic;
using System.Linq;
using ChopChopMeow;
using static Checks;
using static MineOreSteps;
using static MineSteelSupportSteps;
using static SetupSteps;
using static WorldSteps;

internal static class MineSupportChecks {
    public static void Run(GameData data) {
        Test(CheckWorkersFetchSupportsAndStopAtTheSteelGoal, data);
        Test(CheckARealSteelBeamDeliveredToSupplyLetsMinersWorkSafelyPastTheLimit, data);
        Test(CheckACaveInCanDestroyASteelSupportAndTheCrewCanFitAReplacement, data);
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
        world.Mines.SectionOpened += (_, section, _) => sections.Add(section);
        MineCaveInSteps.SetCaveInRolls(world);
        world.Mines.SetSafety(mine, MineSafety.DigPastTimberLimit);
        Work(world, 40, () => new MinePassage(mine).OpenLength > 20);
        Require(sections.SequenceEqual([new MineSection(20, .05f)]) && mine.MineTimberSupports == 0b1111,
            "digging past 20 m must fit timber at the next support point and give the new section one 5% chance");
        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        Require(loaded.Find(mine.Id) is { MineTimberSupports: 0b1111, MineSafety: MineSafety.DigPastTimberLimit },
            "loading must keep timber supports and the setting used to advance past the limit");
    }

    private static void CheckARealSteelBeamDeliveredToSupplyLetsMinersWorkSafelyPastTheLimit(GameData data) {
        var world = FundedWorld(data);
        var mine = OpenIronMine(world);
        var miner = MineCaveInSteps.AddMinerWithTimber(world, mine, 3);
        int firstFitted = 0;
        world.Mines.Steel.FirstSupportFitted += (_, _) => firstFitted++;
        Work(world, 340, () => MinePassage.Length(mine) == 20);
        Require(world.Goals.Status(GoalId.SteelSupports) == GoalStatus.Active, $"the mine must reach its steel support stop. {MinePassage.Length(mine)} m · {miner.Status}");
        var post = world.Add(ThingKind.Signpost, ByTheSea);
        world.Player = post.Pos;
        ProgressionSteps.BuyOne(world, post, Schematics.MetalworkingBook);
        world.Schematics.Read(Schematics.MetalworkingBook);
        Require(world.Construction.PlanKnown(ThingKind.IndustrialCokeFurnace), "the delivered book must teach the casting plan");

        var passage = new MinePassage(mine);
        var furnace = world.Add(ThingKind.IndustrialCokeFurnace, passage.At(-9));
        IndustrialCokeFurnaceSteps.StockFurnace(world, furnace);
        IndustrialCokeFurnaceSteps.AssignOperator(world, furnace, WorkerTier.Skilled);
        Work(world, 120, () => world.ThingsOf(ThingKind.SteelBeam).Count == 1);
        Require(world.ThingsOf(ThingKind.SteelBeam).Count == 1, "the Skilled operator must cast a real beam");
        var beam = world.ThingsOf(ThingKind.SteelBeam)[0];
        DeliverSteelBeam(world, mine, beam);
        Work(world, 90, () => beam.HeavyCarried && passage.Depth(beam.Pos) > -2.5f);
        Require(beam.HeavyCarried && passage.Depth(beam.Pos) is > -2.5f and < 0 && firstFitted == 0,
            "the crew must carry the beam off Supply and toward the portal before it can fit the support");
        world.Deserialize(world.Serialize());
        mine = world.Find(mine.Id)!;
        Work(world, 135, () => MinePassage.Length(mine) > 20);
        Require(MinePassage.Length(mine) > 20 && mine.MineSafety == MineSafety.WorkSafely &&
            world.Goals.Status(GoalId.SteelSupports) == GoalStatus.Completed && firstFitted == 1
            && world.ThingsOf(ThingKind.SteelBeam).Count == 0,
            $"the crew must fit the delivered beam and safely advance past the timber limit. {miner.Status}");
        string save = world.Serialize();
        world.Deserialize(save);
        mine = world.Find(mine.Id)!;
        Require(mine.MineSteelSupports == 8 && world.Goals.Status(GoalId.SteelSupports) == GoalStatus.Completed && firstFitted == 1,
            "loading must restore the fitted beam and its milestone without emitting another event");
    }

    private static void CheckACaveInCanDestroyASteelSupportAndTheCrewCanFitAReplacement(GameData data) {
        var world = FundedWorld(data);
        var mine = OpenIronMine(world);
        var miner = MineCaveInSteps.AddMinerWithTimber(world, mine, 3);
        Work(world, 340, () => MinePassage.Length(mine) == 20);
        var passage = new MinePassage(mine);
        var helper = AddWorker(world, passage.Door);
        var beam = world.Add(ThingKind.SteelBeam, passage.At(-3.7f), 1, passage.Inward.Angle());
        int milestones = 0;
        world.Mines.Steel.FirstSupportFitted += (_, _) => milestones++;
        Work(world, 230, () => MinePassage.Length(mine) == 25);
        Require(MinePassage.Length(mine) == 25 && world.Find(beam.Id) == null && mine.MineSteelSupports == 8,
            $"the first beam must hold the passage up to the next support point. {MinePassage.Length(mine)} m · {miner.Status}");
        world.Player = passage.Door;
        Require(world.Transfer(mine.Output!, world.Backpack, "stone", 1) == 1, "make room for the first piece in the unsupported section");
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        MineCaveInSteps.SetCaveInRolls(world, 0);
        Give(world, "steel_pick");
        WorkMineFace(world, mine);
        Require(mine.MineRubble > 0 && mine.MineSteelSupports == 0 && mine.MineSafety == MineSafety.WorkSafely,
            $"opening the unsupported 25 m section can destroy the installed support at 20 m. {MinePassage.Length(mine)} m, {mine.MineSafety}, {world.GatherBlock(mine)}");
        world.SetDuty(miner, mine, JobKind.Mine, false);
        Give(world, "steel_shovel");
        for (int layer = 0; layer < 10; layer++) WorkMineFace(world, mine);
        Require(world.Mines.SupportBlock(mine) == MineSupports.NeedsSteel, "the shovel must stop for a replacement steel support");
        world.Player = passage.Door;
        var replacement = world.Add(ThingKind.SteelBeam, passage.At(-3.7f), 1, passage.Inward.Angle());
        world.SetDuty(helper, mine, JobKind.Mine, true);
        Work(world, 135, () => mine.MineSteelSupports != 0);
        Require(mine.MineSteelSupports == 8 && milestones == 1 && world.Find(replacement.Id) == null,
            "the crew must fit a new beam without repeating the first support event");
        WorkMineFace(world, mine);
        Require(MinePassage.Length(mine) > 20 && mine.MineRubble > 0, "the fitted replacement must let the player clear the next layer safely");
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
        MineCaveInSteps.SetCaveInRolls(world);
        world.Mines.SectionOpened += (_, section, _) => risks.Add(section);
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
        var mine = OpenIronMine(world);
        var passage = new MinePassage(mine);
        var first = AddWorker(world, passage.At(1));
        var second = AddWorker(world, passage.At(-2));
        var outside = AddWorker(world, passage.At(-3));
        world.Mines.SetSafety(mine, MineSafety.DigPastTimberLimit);
        first.Pos = passage.At(-4);
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        second.Pos = passage.At(1);
        Work(world, .25f);
        world.Mines.SetSafety(mine, MineSafety.WorkSafely);
        Require(first.WageDue == 2 * first.Wage && second.WageDue == 2 * second.Wage && outside.WageDue == outside.Wage,
            "both unsafe settings must double the whole wage for any worker inside, with no premium outside");
        int due = world.DailyWages;
        int coins = world.Coins;
        string saved = world.Serialize();
        world.PayWages();
        world.Deserialize(saved);
        Require(world.DailyWages == due, "loading must restore the whole day's premium even after Work safely is restored");
        RunUntilDawn(world);
        Require(world.Coins == coins - due && world.Profits[^1] == -due &&
            world.DailyWages == first.Wage + second.Wage + outside.Wage, "at dawn, charge the premium once and count it in the day's profit");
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
