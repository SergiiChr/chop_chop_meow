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
        Test(CheckAFallAtFifteenMetresStopsHalfwayBetweenSupports, data);
        Test(CheckACaveInInterruptsFittingUntilTheGuestClearsTheSite, data);
        Test(CheckTimberLimitCaveInKillsTheMinerAndLeavesEarlierSupports, data);
        Test(CheckWorkersMiningCoveredOreDieInTheFall, data);
        Test(CheckCoveredOreAndSupportsReturnThroughSafeClearing, data);
        Test(CheckBuriedDeepOreKeepsItsSurveyReserveThroughReloadAndClearing, data);
        Test(CheckIgnoringSafetyDuringClearingCanCauseASecondCaveIn, data);
    }

    private static void CheckACaveInInterruptsFittingUntilTheGuestClearsTheSite(GameData data) {
        var world = FundedWorld(data);
        var mine = OpenIronMine(world);
        Give(world, "steel_pick");
        Give(world, "wood");
        for (int i = 0; i < 8; i++) ExcavateLayer(world, mine);
        world.ResetGather();
        var passage = new MinePassage(mine);
        world.Player = passage.At(4.4f, .9f);
        var site = passage.At(4.82f);
        var guest = world.Arrive("guest", GuestId);
        SetCaveInRolls(world, 0);
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        world.Construction.Build(ThingKind.TimberSupport, site);
        Work(world, .35f);
        Require(world.Me.TimberFitting is { Depth: 5, Seconds: > 0 }, "the player must be fitting the post when the guest digs");
        world.As(guest, () => {
            Give(world, "steel_pick");
            WorkMineFace(world, mine);
        });
        Require(MinePassage.Length(mine) == 2.5f && world.Me.TimberFitting == null && world.Backpack["wood"] == 1,
            "a collapse must cancel the buried fitting immediately and leave the Wood in the backpack");
        Require(world.Mines.TimberSupportAt(site) == null, "a support cannot be fitted through rubble");
        world.As(guest, () => {
            Give(world, "steel_shovel");
            for (int i = 0; i < 10; i++) WorkMineFace(world, mine);
        });
        Require(MinePassage.Length(mine) == 5 && world.Mines.SupportBlock(mine) == MineSupports.NeedsTimber,
            "the guest must be able to shovel back to the first support point");
        world.Player = passage.At(4.4f, .9f);
        world.Construction.Build(ThingKind.TimberSupport, site);
        Work(world, 3, () => MineSupports.HasTimber(mine, 5));
        Require(MineSupports.HasTimber(mine, 5) && world.Backpack["wood"] == 0 && mine.MineRubble == 1,
            "the player must be able to seat the support with the original Wood before the last layer is cleared");
    }

    private static void CheckAFallAtFifteenMetresStopsHalfwayBetweenSupports(GameData data) {
        var world = FundedWorld(data);
        var mine = OpenIronMine(world);
        var miner = AddMinerWithTimber(world, mine, 2);
        Work(world, 200, () => MinePassage.Length(mine) == 15);
        Require(MinePassage.Length(mine) == 15 && mine.MineTimberSupports == 0b11, "the crew must reach 15 m with timber at 5 and 10 m");
        var passage = new MinePassage(mine);
        var caught = AddWorker(world, passage.At(7.75f));
        var safe = AddWorker(world, passage.At(7.25f));
        Give(world, "steel_pick");
        SetCaveInRolls(world, 0);
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        WorkMineFace(world, mine);
        Require(MinePassage.Length(mine) == 7.5f && mine.MineTimberSupports == 0b1,
            $"a fall at 15 m must break only the 10 m support and leave 7.5 m open. Saw {MinePassage.Length(mine)} m and {mine.MineTimberSupports}.");
        Require(miner.Health == 0 && caught.Health == 0 && world.Workers.Single() == safe && safe.Health == 100,
            "the fall must kill the miner and the bystander at 7.75 m but spare the worker at 7.25 m");
        Require(safe.WageDue == 2 * safe.Wage, "the surviving worker must keep the unsafe wage");
        Require(world.ThingsOf(ThingKind.HumanCorpse).Count == 2 && world.ThingsOf(ThingKind.Grave).Single().Inventory["steel_pick"] == 1,
            "each victim must leave one body and the miner must leave the pickaxe");
        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        Require(loaded.Workers.Single().Id == safe.Id && loaded.ThingsOf(ThingKind.HumanCorpse).Count == 2,
            "loading a cave-in must keep the survivor and both deaths");
        var box = loaded.ThingsOf(ThingKind.Grave).Single();
        loaded.Player = passage.At(1);
        Require(!loaded.Reaches(box) && box.Inventory["steel_pick"] == 1, "the buried pickaxe must stay out of reach through a save");
        mine = loaded.Find(mine.Id)!;
        var replacement = loaded.Workers.Single();
        replacement.Tool = "steel_shovel";
        loaded.SetDuty(replacement, mine, JobKind.Mine, true);
        Require(MinePassage.Length(mine) == 7.5f && mine.MineTimberSupports == 1, "the 5 m support and open floor must survive a reload");
        Work(loaded, 35, () => MinePassage.Length(mine) == 10);
        Require(MinePassage.Length(mine) == 10 && loaded.Mines.SupportBlock(mine) == MineSupports.NeedsTimber,
            "the survivor must need replacement timber at 10 m");
        Give(loaded, "wood", 2);
        Require(loaded.Mines.Supply(mine, "wood", 2) == 2, "the crew must be able to resupply");
        Work(loaded, 175, () => mine.MineRubble == 0);
        Require(MinePassage.Length(mine) == 15.25f && mine.MineTimberSupports == 0b111 && loaded.Reaches(box),
            "the survivor must replace the 10 m support, fit the 15 m support and uncover the recovery box");
        Require(loaded.Transfer(box.Inventory, loaded.Backpack, "steel_pick", 1) == 1, "the uncovered pickaxe must be recoverable");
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

    private static void CheckTimberLimitCaveInKillsTheMinerAndLeavesEarlierSupports(GameData data) {
        var world = FundedWorld(data);
        var mine = OpenIronMine(world);
        var miner = AddMinerWithTimber(world, mine, 5);
        SetCaveInRolls(world, .05f, .049f);
        world.Mines.SetSafety(mine, MineSafety.DigPastTimberLimit);
        Work(world, 380, () => mine.MineLastIncidentDay > 0);
        Require(MinePassage.Length(mine) == 22.5f && mine.MineTimberSupports == 0b1111,
            $"the first risky section must survive, then the fall must break the 25 m support and stop halfway to 20 m. Saw {MinePassage.Length(mine)} m.");
        Require(miner.Health == 0 && world.Workers.Count == 0, "the miner caught in a timber-limit fall must die");
        Give(world, "steel_shovel");
        WorkMineFace(world, mine);
        Require(MinePassage.Length(mine) == 22.5f && mine.MineSafety == MineSafety.WorkSafely && world.Mines.SupportBlock(mine) == MineSupports.NeedsSteel,
            "safe clearing beyond 20 m must still require steel");
        RunUntilDusk(world);
        Require(world.Workers.Count == 0 && !miner.OnMedicalLeave, "a dead miner must not return on medical leave");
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
        Require(loaded.Workers.Count == 0, "the off-duty miner inside the buried section must not survive the collapse");
        miner = AddWorker(loaded, Mines.Door(mine));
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

    private static void CheckWorkersMiningCoveredOreDieInTheFall(GameData data) {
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
        Require(worker.Health == 0 && !world.Workers.Contains(worker) && world.Mines.DepositPassage(ore) == null,
            "a cave-in must kill a worker digging ore in its path");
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
        int days = MineCaveIns.DaysSinceIncident(mine, world.Day);
        Require(MineCaveIns.BoardText(days) == "1 day since the last incident" &&
            MineCaveIns.BoardText(days, onBoard: true) == "1 day\nsince the\nlast incident",
            "the mine panel and board must show one day at the next dawn");
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        WorkMineFace(world, mine);
        Require(MinePassage.Length(mine) == 2.5f && mine.MineSafety == MineSafety.WorkSafely && mine.MineLastIncidentDay == 2,
            "the first unsupported clearing stroke must be able to bring down more passage and reset the board again");
    }
}
