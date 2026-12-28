using System;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;
using static EconomySteps;
using static PlayerSteps;
using static SulfurQuarrySteps;

/// <summary>Checks of discovering and completing goals.</summary>
public static class GoalChecks {
    public static void Run(GameData data) {
        Test(CheckADeliveriesJobMeetsTheGoalOfAssigningAJob, data);
        Test(CheckSeeingOreUnlocksSteelToolsAndSurvivesLoading, data);
        Test(CheckSteelToolsGoalWaitsForBothAHammerAndAPickaxe, data);
        Test(CheckStairwayToHeavenCompletesWithHandGatheredSulfur, data);
        Test(CheckStairwayToHeavenCompletesWithQuarrySulfur, data);
        Test(CheckGoalsUnlockAndCompleteIndependently, data);
        Test(CheckSettlementRemembersWhatItHasHad, data);
        Test(CheckAGoalInTheLogShowsWhatItNamesAndEverythingNeededToMakeIt, data);
        Test(CheckWinterFoodGoalAppearsAtTheFirstAutumnDawn, data);
        Test(CheckWinterFoodGoalCountsCarriedCansAndFollowsTheCurrentSupply, data);
        Test(CheckWinterFoodGoalRecognizesAnotherCannedDefinition);
        Test(CheckWinterFoodGoalRestoresEachPlayersOwnSupply, data);
    }

    /// <summary>
    /// A worker given the trading post's deliveries, by being assigned there or by having the job ticked, meets the
    /// starter goal of assigning a job, as a job anywhere else does.
    /// </summary>
    private static void CheckADeliveriesJobMeetsTheGoalOfAssigningAJob(GameData data) {
        foreach (bool ticked in new[] { false, true }) {
            var world = EmptyWorld(data);
            var sign = world.Add(ThingKind.Signpost, ByTheSea);
            var worker = AddWorker(world, sign.Pos + Vector2.One);
            Require(!world.Reached("assigned"), "a worker with no job should not meet the goal of assigning one");
            if (ticked) world.SetDuty(worker, sign, JobKind.Deliveries, true); else world.Assign(worker, sign);
            Require(World.HasDuty(worker, sign.Id, JobKind.Deliveries) && world.Reached("assigned"),
                $"a worker {(ticked ? "given deliveries by ticking the job" : "assigned to the trading post")} should meet the goal of assigning a job");
        }
    }

    private static void CheckSeeingOreUnlocksSteelToolsAndSurvivesLoading(GameData data) {
        var world = EmptyWorld(data);
        var ore = world.Add(ThingKind.Iron, world.Player + Vector2.Right * (data.SightRadius + 5), 40);
        world.Add(ThingKind.LooseCoal, world.Player + Vector2.Right * 2, 1);
        world.Look();
        Require(world.Goals.Status(GoalId.SteelTools) == GoalStatus.Hidden, "loose coal and an unseen deposit should leave Steel tools hidden");
        var home = world.Player;
        world.Player = ore.Pos;
        world.Look();
        Require(world.Goals.Status(GoalId.SteelTools) == GoalStatus.Active, "seeing a mineable deposit should reveal Steel tools immediately");
        world.Player = home;
        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        Require(loaded.Goals.Status(GoalId.SteelTools) == GoalStatus.Active, "loading out of sight of ore should keep Steel tools visible");
    }

    private static void CheckSteelToolsGoalWaitsForBothAHammerAndAPickaxe(GameData data) {
        var world = EmptyWorld(data);
        world.Add(ThingKind.Coal, world.Player + Vector2.Right * 2, 40);
        world.Look();
        Achieve(world, "steel_pick");
        Require(world.Goals.Status(GoalId.SteelTools) == GoalStatus.Active, "a steel pickaxe alone should leave Steel tools open");
        Achieve(world, "steel_hammer");
        Require(world.Goals.Status(GoalId.SteelTools) == GoalStatus.Completed, "having had both tools should complete Steel tools");
    }

    private static void CheckStairwayToHeavenCompletesWithHandGatheredSulfur(GameData data) {
        var goal = Array.Find(Goals.Entries.ToArray(), entry => entry.Title == "Stairway to heaven");
        Require(goal != null, "the Goal Log should have a Stairway to heaven entry for the review fixture");
        var world = EmptyWorld(data);
        Achieve(world, Saltpeter.Seen);
        Require(world.Goals.Status(goal.Id) == GoalStatus.Hidden, "seeing saltpeter alone should leave Stairway to heaven hidden");
        Achieve(world, Goals.StairwayToHeavenReview);
        Require(world.Goals.Status(goal.Id) == GoalStatus.Active, "the review fixture should show the goal before the settlement obtains Sulfur");

        var deposit = world.Add(ThingKind.SulfurDeposit, CraterFloor, 1);
        GatherUntil(world, deposit, SulfurDeposit.Item, 1);
        Require(world.Backpack[SulfurDeposit.Item] == 1 && world.Goals.Status(goal.Id) == GoalStatus.Completed,
            "one hand-gathered Sulfur should complete Stairway to heaven");
        Drop(world, SulfurDeposit.Item);
        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        Require(loaded.Goals.Status(goal.Id) == GoalStatus.Completed, "loading without Sulfur in the backpack should keep the goal completed");
    }

    private static void CheckStairwayToHeavenCompletesWithQuarrySulfur(GameData data) {
        var world = EmptyWorld(data);
        Achieve(world, Goals.StairwayToHeavenReview);
        world.Player = CraterFloor + Vector2.Right * 3.25f;
        var quarry = BuildQuarry(world);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, CraterFloor + Vector2.Down * 4));
        var miner = AddWorker(world, CraterFloor + Vector2.Down * 1.6f);
        var hauler = AddWorker(world, chest.Pos + Vector2.Left * .7f);
        miner.Tool = "steel_pick";
        world.SetDuty(miner, quarry, JobKind.Mine, true);
        world.SetDuty(hauler, quarry, JobKind.Haul, true);
        Require(world.Goals.Status(GoalId.StairwayToHeaven) == GoalStatus.Active, "building and staffing the quarry should leave the goal active until it produces Sulfur");
        RunUntilSulfur(world, miner, _ => quarry.Output![SulfurDeposit.Item] == 1, 10, "the miner should put the first Sulfur on the pallet");
        Require(world.Goals.Status(GoalId.StairwayToHeaven) == GoalStatus.Completed && world.Backpack[SulfurDeposit.Item] == 0,
            "the first Sulfur on the quarry pallet should complete the settlement's goal");
        RunUntilSulfur(world, hauler, _ => chest.Inventory[SulfurDeposit.Item] > 0, 10, "the hauler should deliver quarry Sulfur to storage");
        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        Require(loaded.Find(chest.Id)!.Inventory[SulfurDeposit.Item] > 0 && loaded.Goals.Status(GoalId.StairwayToHeaven) == GoalStatus.Completed,
            "after loading, storage should hold the delivered Sulfur and the goal should still be completed");
    }

    private static void CheckGoalsUnlockAndCompleteIndependently(GameData data) {
        var world = EmptyWorld(data);
        foreach (var id in new[] { GoalId.Trade, GoalId.SteelBar, GoalId.SteelParts, GoalId.Mines })
            Require(world.Goals.Status(id) == GoalStatus.Hidden, $"{id} should be hidden in a fresh settlement");

        Achieve(world, "bench", "furnace");
        Require(world.Goals.Status(GoalId.Campfire) == GoalStatus.Active, "building stations should leave the campfire goal open");
        Require(world.Goals.Status(GoalId.Bench) == GoalStatus.Completed, "the bench goal can be completed before the campfire");
        Require(world.Goals.Status(GoalId.Trade) == GoalStatus.Active, "the bench should reveal Road to riches");
        Require(world.Goals.Status(GoalId.SteelBar) == GoalStatus.Active, "the furnace should reveal Hotter than fire");

        Achieve(world, "steel_bar");
        Require(world.Goals.Status(GoalId.SteelParts) == GoalStatus.Active, "the first steel bar should reveal Too soft");
        Require(world.Goals.Status(GoalId.Mines) == GoalStatus.Hidden, "Infinite power should stay hidden before the first steel parts");
        Achieve(world, "steel_parts");
        Require(world.Goals.Status(GoalId.Mines) == GoalStatus.Active, "completing Too soft should reveal Infinite power");
        foreach (var ore in new[] { ThingKind.Iron, ThingKind.Coal }) OpenMine(world.Add(ThingKind.Mine, Cliff.Of(ore).MineSpot));
        Require(world.Goals.Status(GoalId.Mines) == GoalStatus.Active, "iron and coal mines should leave the tin mine to build");
        OpenMine(world.Add(ThingKind.Mine, Cliff.Of(ThingKind.Tin).MineSpot));
        Require(world.Goals.Status(GoalId.Mines) == GoalStatus.Completed, "open iron, coal and tin mines should complete Infinite power");
    }

    private static void CheckSettlementRemembersWhatItHasHad(GameData data) {
        var fresh = new World(data);
        Require(fresh.Had("steel_axe") && fresh.Had("berries") && !fresh.Had("stone") && !fresh.Had("stone_chisel") && !fresh.Had("planks"), "a new settlement should know only what it starts with");
        Require(fresh.Had("steel_parts") && fresh.Had("steel_sheet") && fresh.Had("iron_ore") && fresh.Had("coal"),
            "what the starting axe and bottle are made of should count as had along with them");
        Require(!fresh.Had("tin_ore"), "the starting steel bottle must not reveal tin in the settlement's history");
        var world = EmptyWorld(data);
        var tin = world.Add(ThingKind.Tin, Site(0, 0), 400);
        world.Player = tin.Pos;
        Give(world, "steel_pick", 1);
        GatherUntil(world, tin, "tin_ore", 4);
        Require(world.Had("tin_ore") && !world.Had("steel_pick"), "gathering should mark the ore as had, and a tool only handed over should not be");
        Give(world, "stone", 2);
        Require(world.Craft("stone_chisel"), "two stone should queue a stone chisel");
        SafeTick(world, data.Recipes["stone_chisel"].Seconds + 1);
        Require(world.Had("stone_chisel") && world.Had("stone"), "crafting should mark the product as had, and the stone it is made of with it");
        Require(!world.Had("iron_ore"), "ore nobody dug and nothing was made of should not count as had");
        Achieve(world, "iron_bar");
        Require(world.Had("iron_bar") && world.Had("iron_ore") && !world.Had("steel_bar"), "what the settlement's milestones say it made should count as had with its ingredients, and what is made of it should not");
        string save = world.Serialize();
        var loose = world.Add(ThingKind.LooseCoal, Site(2, 0), 1);
        world.Player = loose.Pos; world.Gather(loose, Step);
        var loaded = new World(data, false); loaded.Deserialize(save);
        Require(world.Had("coal") && loaded.Had("tin_ore") && !loaded.Had("coal"), "a save should keep what the settlement had when it was written");
    }

    /// <summary>A goal that appears in the Goal Log shows its buildings and items on the map, with what they are made of and the tools they take.</summary>
    private static void CheckAGoalInTheLogShowsWhatItNamesAndEverythingNeededToMakeIt(GameData data) {
        var world = EmptyWorld(data);
        Require(world.MapDiscovery.Of("steel_pick") == MapState.Undiscovered, "a steel pickaxe should stay undiscovered while no goal in the log names it");
        Achieve(world, Goals.OreSeen);
        Require(world.MapDiscovery.Of("steel_pick") == MapState.NotMade, "Steel tools appearing should show the steel pickaxe it names");
    }

    private static void CheckWinterFoodGoalAppearsAtTheFirstAutumnDawn(GameData data) {
        var world = EmptyWorld(data);
        const GoalId id = GoalId.WinterFood;
        Require(world.Goals.Status(id) == GoalStatus.Hidden, "the goal should stay hidden when the game starts in spring");
        SkipClock(world, 60 * data.DaySeconds - world.Time - 1);
        Require(world.Goals.Status(id) == GoalStatus.Hidden, "the goal should stay hidden on the last night of summer");
        RunUntilDawn(world);
        Require(world.Season == Season.Autumn && world.Goals.Status(id) == GoalStatus.Active,
            "the first autumn dawn should reveal the goal");
        SkipClock(world, 60 * data.DaySeconds);
        Require(world.Season == Season.Spring && world.Goals.Status(id) == GoalStatus.Active,
            "a goal the first autumn revealed should stay in the log across years");
    }

    private static void CheckWinterFoodGoalCountsCarriedCansAndFollowsTheCurrentSupply(GameData data) {
        var world = EmptyWorld(data);
        SkipClock(world, 60 * data.DaySeconds);
        Give(world, "canned_jam", 29); Give(world, "canned_meat_stew"); Give(world, "meat_stew"); Give(world, World.Crate);
        Require(world.Goals.CannedFoodDays == 30.5 && world.Goals.Status(GoalId.WinterFood) == GoalStatus.Completed,
            "29 cans of jam and one can of stew should cover 30.5 days, with the fresh stew leaving the total alone");
        Require(world.MoveInCrate(0, "canned_meat_stew", 1, packing: true) == 1, "the can should go into the carried crate");
        Require(world.Goals.CannedFoodDays == 30.5, "packing a can in a carried crate should keep it in the player's supply");
        world.Consume("canned_jam");
        Require(world.Goals.CannedFoodDays == 29.5 && world.Goals.Status(GoalId.WinterFood) == GoalStatus.Active,
            "eating one jam should cost one day of supplies and reopen the goal");
        var chest = world.Add(ThingKind.Chest, world.Player + Vector2.Right * 2);
        string crate = world.Backpack.Items.Keys.Single(World.IsPacked);
        Require(world.Transfer(world.Backpack, chest.Inventory, crate, 1) == 1 && world.Goals.CannedFoodDays == 28,
            "a crate transferred into settlement storage should leave the player's supply");
        Require(world.Transfer(chest.Inventory, world.Backpack, crate, 1) == 1 && world.Goals.CannedFoodDays == 29.5,
            "taking the crate back should restore its cans to the player's supply");
    }

    private static void CheckWinterFoodGoalRecognizesAnotherCannedDefinition() {
        const string ration = "sealed_ration";
        var data = GameData.Create();
        data.Items.Add(ration, new ItemDef { Name = "Sealed ration", Food = true, Canned = true, Hunger = 75 });
        data.Sources.Add(ration, new SourceDef { How = "Test supply" });
        var world = EmptyWorld(data);
        Give(world, ration, 3);
        Require(world.Goals.CannedFoodDays == 2.25, "three new cans restoring 75% hunger each should cover 2.25 days by their definition alone");
    }

    private static void CheckWinterFoodGoalRestoresEachPlayersOwnSupply(GameData data) {
        var world = EmptyWorld(data);
        SkipClock(world, 90 * data.DaySeconds);
        var guest = world.Arrive("winter-food-guest", 2);
        Give(world, "canned_jam", 30); Give(guest, "canned_meat_stew", 2); Give(guest, World.Crate);
        Require(world.As(guest, () => world.MoveInCrate(0, "canned_meat_stew", 2, packing: true)) == 2, "the guest should be carrying two packed cans");
        string save = world.Serialize();
        world.Consume("canned_jam");
        Require(world.Goals.Status(GoalId.WinterFood) == GoalStatus.Active, "the host should be below the target before loading");
        var loaded = EmptyWorld(data);
        loaded.Deserialize(save);
        Require(loaded.Season == Season.Winter && loaded.Goals.CannedFoodDays == 30 && loaded.Goals.Status(GoalId.WinterFood) == GoalStatus.Completed,
            "loading should restore the host's 30 days and the goal's completed status");
        loaded.LocalId = loaded.Arrive("winter-food-guest", 3).Id;
        Require(loaded.Goals.CannedFoodDays == 3 && loaded.Goals.Status(GoalId.WinterFood) == GoalStatus.Active,
            "the returning guest should still see only their own three days of supplies");
    }
}
