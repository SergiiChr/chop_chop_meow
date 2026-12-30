using System.Collections.Generic;
using System.Linq;
using ChopChopMeow;
using static Checks;
using static MineCaveInSteps;
using static MineOreSteps;
using static SetupSteps;
using static WorldSteps;

internal static class MineCaveInChecks {
    public static void Run(GameData data) {
        Test(CheckACaveInClosesThePassageAndRestoresSafeWork, data);
        Test(CheckTimberLimitCaveInDestroysTheNearestSupportAndInjuresTheCrew, data);
        Test(CheckWorkersMiningCoveredOreCanBeInjured, data);
        Test(CheckCoveredOreAndSupportsReturnThroughSafeClearing, data);
        Test(CheckBuriedDeepOreKeepsItsSurveyReserveThroughReloadAndClearing, data);
        Test(CheckIgnoringSafetyDuringClearingCanCauseASecondCaveIn, data);
    }

    private static void CheckACaveInClosesThePassageAndRestoresSafeWork(GameData data) {
        var world = FundedWorld(data);
        var mine = OpenIronMine(world);
        Give(world, "steel_pick");
        SetCaveInRolls(world, .29f);
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        for (int i = 0; i < 8; i++) ExcavateLayer(world, mine);
        world.Add(ThingKind.Chest, new MinePassage(mine).At(1.68f));
        var guest = world.Arrive("guest", GuestId);
        guest.Pos = new MinePassage(mine).At(4);
        world.Depart(guest.Id);
        WorkMineFace(world, mine);
        var passage = new MinePassage(mine);
        Require(passage.OpenLength == 2.5f && !world.CanStand(passage.At(4)), "a fall without supports must close the passage halfway to the portal");
        Require(mine.MineSafety == MineSafety.WorkSafely && passage.Contains(world.Player),
            "a cave-in must immediately return to Work safely and leave the player on open ground");
        var returned = world.Arrive("guest", GuestId);
        Require(passage.Contains(returned.Pos) && world.CanStand(returned.Pos) && world.CanStand(world.Player),
            "both players must reach clear ground beside the chest, including a player signed out in the fall");
    }

    private static void CheckTimberLimitCaveInDestroysTheNearestSupportAndInjuresTheCrew(GameData data) {
        var world = FundedWorld(data);
        var mine = OpenIronMine(world);
        var miner = AddMinerWithTimber(world, mine, 5);
        SetCaveInRolls(world, .05f, .049f);
        world.Mines.SetSafety(mine, MineSafety.DigPastTimberLimit);
        Work(world, 380, () => mine.MineLastIncidentDay > 0);
        Require(MinePassage.Length(mine) == 22.5f && mine.MineTimberSupports == 0b1111,
            $"the first risky section must survive, then the fall must take the 25 m support and cover back to halfway toward 20 m. Saw {MinePassage.Length(mine)} m and {miner.Status}.");
        Require(miner.Health == 70 && miner.WageDue == 2 * miner.Wage && new MinePassage(mine).Contains(miner.Pos),
            "the miner must retreat injured and keep the unsafe wage for the day");
        Require(mine.MineSafety == MineSafety.WorkSafely && world.Mines.SupportBlock(mine) == MineSupports.NeedsSteel,
            "the unsupported timber depth must still require steel after the fall");
        RunUntilDusk(world);
        Require(miner.MedicalLeaveReturnDay == world.Day + 4, "a worker at 70% health must receive three full days of medical leave");
        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        var restored = loaded.Workers.Single(w => w.Id == miner.Id);
        Require(restored.Health == miner.Health && restored.MedicalLeaveReturnDay == miner.MedicalLeaveReturnDay
            && restored.WageDue == miner.WageDue,
            "a save must keep the miner's injury, medical leave and unsafe wage after a cave-in");
    }

    private static void CheckCoveredOreAndSupportsReturnThroughSafeClearing(GameData data) {
        var world = FundedWorld(data);
        var mine = OpenIronMine(world);
        var miner = AddMinerWithTimber(world, mine, 1);
        Work(world, 55, () => MinePassage.Length(mine) >= 6.25f);
        world.Assign(miner, null);
        Give(world, "steel_pick");
        var deposits = world.ThingsOf(ThingKind.Iron).ToArray();
        Require(deposits.Length == 2 && WorkOreToExhaustion(world, mine, deposits[0]) == 134, "the first exposed deposit must be fully worked");
        world.Player = new MinePassage(mine).At(5.7f);
        world.ResetGather();
        world.Gather(deposits[1], data.GatherSeconds);
        Require(deposits[1].Remaining == 130, "the second exposed deposit must be partially worked");
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        for (int i = 0; i < 15; i++) ExcavateLayer(world, mine);
        SetCaveInRolls(world, 0);
        WorkMineFace(world, mine);
        Require(MinePassage.Length(mine) == 2.5f && mine.MineTimberSupports == 0 && world.Mines.DepositPassage(deposits[1]) == null,
            "the fall must take the only timber support and cover both deposits");
        int stone = mine.Output!["stone"];
        int id = mine.Id;
        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        mine = loaded.Find(id)!;
        Require(mine.MineLastIncidentDay == loaded.Day && MinePassage.Length(mine) == 2.5f, "the board date and closed floor must survive a load");
        Require(loaded.GatherBlock(mine)?.Contains("shovel") == true, "a pickaxe cannot clear rubble");
        miner = loaded.Workers.Single();
        miner.Tool = "steel_shovel";
        loaded.SetDuty(miner, mine, JobKind.Mine, true);
        Work(loaded, 50, () => miner.Status == MineSupports.NeedsTimber);
        Require(MinePassage.Length(mine) == 5 && miner.Status == MineSupports.NeedsTimber, "clearing must wait at the first missing support");
        Give(loaded, "wood", 2);
        Require(loaded.Mines.Supply(mine, "wood", 2) == 2, "Supply must accept replacement timber");
        Work(loaded, 100, () => mine.MineRubble == 0);
        Require(MinePassage.Length(mine) == 10.25f && mine.MineTimberSupports == 0b11 && mine.Output!["stone"] == stone,
            "the miner must fit both supports and clear to the former face without excavating more stone");
        Require(loaded.ThingsOf(ThingKind.Iron).Count == 3 && loaded.Find(deposits[0].Id)?.Remaining == 0
            && loaded.Find(deposits[1].Id) is Thing reclaimed && reclaimed.Remaining == 130 && loaded.Mines.DepositPassage(reclaimed) != null,
            "clearing must uncover the same spent and partly worked deposits without creating or refilling either one");
    }

    private static void CheckWorkersMiningCoveredOreCanBeInjured(GameData data) {
        var world = FundedWorld(data);
        var mine = OpenIronMine(world);
        Give(world, "steel_pick");
        SetCaveInRolls(world, .99f, 0);
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        for (int i = 0; i < 28; i++) ExcavateLayer(world, mine);
        var passage = new MinePassage(mine);
        var ore = world.ThingsOf(ThingKind.Iron).Last();
        TakeEverything(world, world.Add(ThingKind.Chest, passage.At(-3.5f, 2.5f)));
        var worker = AddWorker(world, passage.At(passage.Depth(ore.Pos)));
        worker.Tool = "steel_pick";
        world.Assign(worker, ore);
        Work(world, 2, () => worker.WorkState == WorkerWorkState.Gathering);
        Require(worker.WorkState == WorkerWorkState.Gathering, "the worker must be digging ore before the cave-in");
        WorkMineFace(world, mine);
        Require(worker.Health == 70 && world.Mines.DepositPassage(ore) == null,
            "a cave-in must injure a worker digging ore in its path");
    }

    private static void CheckBuriedDeepOreKeepsItsSurveyReserveThroughReloadAndClearing(GameData data) {
        var world = FundedWorld(data);
        var cliff = Cliff.All.Single(cliff => cliff.Ore == ThingKind.Iron && cliff.DeepOre == ThingKind.Coal);
        var mine = world.Add(ThingKind.Mine, cliff.MineSpot);
        OpenMine(mine);
        Give(world, "steel_pick");
        Give(world, "steel_shovel");
        world.Player = Mines.Door(mine);
        SetCaveInRolls(world);
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        ExcavateAndCollectStone(world, mine, 88);
        SetCaveInRolls(world, 0);
        WorkMineFace(world, mine);
        var deposit = world.ThingsOf(ThingKind.Coal).Single();
        Require(MinePassage.Length(mine) == 12.5f && world.Mines.DepositPassage(deposit) == null,
            "the cave-in at 25 m must bury the newly exposed deep coal deposit");

        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        mine = loaded.Find(mine.Id)!;
        var buried = loaded.Find(deposit.Id)!;
        Require(buried is { Kind: ThingKind.Coal, Remaining: 134 } && loaded.Mines.DepositPassage(buried) == null,
            "the buried deposit must keep its original ID, kind and yield in the save");
        SetCaveInRolls(loaded);
        loaded.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        while (mine.MineRubble > 0) {
            int before = mine.MineRubble;
            WorkMineFace(loaded, mine);
            Require(mine.MineRubble == before - 1, "each stroke must clear the next layer of mine rubble");
        }
        Require(loaded.ThingsOf(ThingKind.Coal).Single() == buried && loaded.Mines.DepositPassage(buried) != null,
            "clearing must reopen the original deep deposit without making another one");
        var reserve = MineOre.MaximumRecoverableAt(loaded, cliff);
        Require(reserve.Count == 2 && reserve.GetValueOrDefault("iron_ore") == 804 && reserve.GetValueOrDefault("coal") == 268,
            "the survey must keep the original six iron and two coal layers after the fall, reload and clearing");
    }

    private static void CheckIgnoringSafetyDuringClearingCanCauseASecondCaveIn(GameData data) {
        var world = FundedWorld(data);
        var mine = OpenIronMine(world);
        Give(world, "steel_pick");
        Give(world, "steel_shovel");
        SetCaveInRolls(world, .3f, 0, 0);
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        for (int i = 0; i < 28; i++) ExcavateLayer(world, mine);
        WorkMineFace(world, mine);
        Require(MinePassage.Length(mine) == 5 && mine.MineLastIncidentDay == 1, "the first fall must come at 10 m and leave the first 5 m open");
        RunUntilDawn(world);
        Require(MineCaveIns.DaysSinceIncident(mine, world.Day) == 1, "the board must advance at the next dawn");
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        WorkMineFace(world, mine);
        Require(MinePassage.Length(mine) == 2.5f && mine.MineSafety == MineSafety.WorkSafely && mine.MineLastIncidentDay == 2,
            "the first unsupported clearing stroke must be able to bring down more passage and reset the board again");
    }
}
