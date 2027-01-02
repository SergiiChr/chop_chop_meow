using System;
using System.Collections.Generic;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;
using static PlayerSteps;
using static WorkerSteps;
using static EconomySteps;

/// <summary>Checks of crafting: recipes at stations and by hand, the mark, the queue and batches, the tools a recipe needs, the workers who craft or pump a station, and the stations the recipe map shows.</summary>
public static class CraftingChecks {
    public static void Run(GameData data) {
        Test(CheckStationFuelBurnsWhileIdleAndLastsAcrossBatches, data);
        Test(CheckRunningOutOfFuelPausesAndRestoresTheBatch, data);
        Test(CheckCraftLoadsEnoughFuelForTheRecipe, data);
        Test(CheckStationGoesBackToWhatItProducesAfterTheBatchesAsked, data);
        Test(CheckStationWaitsWhileAnotherRecipesGoodsSitInItsSlots, data);
        Test(CheckStationTurnsToAnotherRecipeOnlyWhenFree, data);
        Test(CheckANewStationProducesNothing, data);
        Test(CheckProducingAnotherRecipeWaitsForTheBatchesAskedFirst, data);
        Test(CheckProducingAnotherRecipeWaitsForLeftoversToGo, data);
        Test(CheckProducingNothingLeavesTheStationOnItsRecipe, data);
        Test(CheckTurningToAnotherRecipeTakesTheFuelOut, data);
        Test(CheckTurningKeepsTheInputsTheNewRecipeUses, data);
        Test(CheckTurningSendsTheProductAndUnusedInputsToTheBackpack, data);
        Test(CheckABenchTakesBackTheSteelBarrelItMakes, data);
        Test(CheckOnlyOneWorkerHoldingALoadPumpsTheBellows, data);
        Test(CheckTurningKeepsFuelTheNewRecipeBurns, data);
        Test(CheckTurningSendsTheOldProductOutEvenWhereTheNewRecipeUsesIt, data);
        Test(CheckAStationTakesByHandOnlyWhatItsRecipeUsesOrMakes, data);
        Test(CheckIdleStationStaysOnTheRecipeAskedLast, data);
        Test(CheckDoubleClickLoadsAWholeBatchOnTopOfWhatIsThere, data);
        Test(CheckQueuingSeveralBatchesLoadsEachOfThem, data);
        Test(CheckFurnacesBurnOneFuelAndWaitForSteelHeat, data);
        Test(CheckPlayerWorksAStationOnlyWithinAMetreOfItsEdge, data);
        Test(CheckAnvilNeedsHammering, data);
        Test(CheckPlayerStartsOnlyQueuedBatches, data);
        Test(CheckPlayerFinishesTheWorkersAnvilBatchWithACarriedHammer, data);
        Test(CheckCancelDiscardsAWorkerBatchButKeepsTheQueueAndMark, data);
        Test(CheckCancelDoesNotRefundFuelOrDiscardTheNextBatch, data);
        Test(CheckCancelLeavesAMadeBatchWaitingForRoom, data);
        Test(CheckAnvilHammersOnlyWithASteelHammer, data);
        Test(CheckAnvilHammersABarIntoTwoSheets, data);
        Test(CheckGuestStandingAtAnAnvilHammersIt, data);
        Test(CheckFinishedBatchWaitsForOutputRoom, data);
        Test(CheckStationBatchesAndWhatItProducesSurviveALoad, data);
        Test(CheckStationLoadsMidBatchAndFinishesIt, data);
        Test(CheckEveryBuildingAndHandRecipeShowsOnTheRecipeMapFromTheStart, data);
        Test(CheckABuiltStationShowsWhatItMakesOnTheRecipeMap, data);
        Test(CheckHeldItemsAndSeenResourcesShowOnTheRecipeMap, data);
        Test(CheckHandCraftingNeedsChiselAndTakesTime, data);
        Test(CheckBenchWorksWithACarriedOrSlottedToolWhicheverIsFaster, data);
        Test(CheckRecipeMapHangsItemsUnderWhatTheyAreMadeOutOf, data);
        Test(CheckStoneFurnaceSmeltsTinOreIntoBars, data);
        Test(CheckTinCansNeedASteelHammer, data);
        Test(CheckSteelChiselCarvesAMortarAndWorksTwiceAsFast, data);
        Test(CheckCookingTableCrushesBerriesAndCooksJam, data);
        Test(CheckCanneryAndFurnaceTakeTheirFoodRecipes, data);
        Test(CheckCookingTableGrindsWithACarriedMortar, data);
        Test(CheckCrushingBerriesByHandNeedsACarriedMortar, data);
        Test(CheckAWorkerBesideAStationWalksRoundItToWorkIt, data);
        Test(CheckAWorkerWhoseWorkSpotIsBlockedWorksFromAsNearAsTheyGet, data);
        Test(CheckOnlyFirstFurnaceWorkerPumpsBellows, data);
        Test(CheckPackingStationTakesOnlyItsGoodAndPacksCrates, data);
        Test(CheckBenchKeepsMakingToolsWithNowhereElseToPutThem, data);
        Test(CheckCrewKeepsForgeHot, data);
    }

    private static void CheckStationFuelBurnsWhileIdleAndLastsAcrossBatches(GameData data) {
        var world = EmptyWorld(data);
        var furnace = world.Add(ThingKind.Furnace, world.Player + Vector2.Right);
        world.SetRecipe(furnace, "iron_bar");
        furnace.Burner!.Add("coal", 2);
        SafeTick(world, 3);
        Require(furnace.Burner["coal"] == 1 && furnace.Burn == 12, "Coal should burn for 15 seconds from stocking, even without ore.");
        furnace.Inventory.Add("iron_ore", 4);
        SafeTick(world, 9);
        Require(furnace.Inventory["iron_bar"] == 1 && furnace.Progress == 1 && furnace.Burn == 3 && furnace.Burner["coal"] == 1,
            "The second batch should use the three seconds left from the first Coal.");
        SafeTick(world, 4);
        Require(furnace.Burner.Count == 0 && furnace.Burn == 14 && furnace.Progress == 5, "Fresh Coal should light when the first burns out.");
        var forge = world.Add(ThingKind.Reinforced, world.Player + Vector2.Left);
        forge.Burner!.Add("coal", 1);
        SafeTick(world, 4);
        Require(forge.Burn == 11 && forge.Burner.Count == 0 && forge.Heat == 0, "Even a cold, idle Reinforced furnace should burn stocked Coal.");
    }

    private static void CheckCraftLoadsEnoughFuelForTheRecipe(GameData data) {
        foreach (var (fuel, count) in new[] { ("wood", 3), ("charcoal", 2), ("coal", 1) }) {
            var world = EmptyWorld(data);
            var table = world.Add(ThingKind.Cooktable, world.Player + Vector2.Right);
            Give(world, "raw_meat", 1);
            GiveVessel(world, Water.Empty, Water.Liquid, 1, 1);
            if (fuel != "wood") Give(world, "wood", 1);
            Give(world, fuel, 5);
            world.QueueBatch(table, "meat_stew");
            Require(table.Burner![fuel] == count && world.Backpack[fuel] == 5 - count,
                $"Craft should load just {count} {fuel} for a full stew when the other fuel would fall short.");
            SafeTick(world, 12);
            Require(table.Inventory["meat_stew"] == 1, "The stew should finish without needing a top-up.");
        }
    }

    private static void CheckRunningOutOfFuelPausesAndRestoresTheBatch(GameData data) {
        var world = EmptyWorld(data);
        var station = world.Add(ThingKind.Cannery, world.Player + Vector2.Right);
        world.SetRecipe(station, "canned_meat_stew");
        station.Inventory.Add("meat_stew", 1);
        station.Inventory.Add("tin_can", 1);
        station.Burner!.Add("wood", 1);
        world.Tick(8);
        Require(station.Processing && station.Progress == 5 && station.Inventory.Count == 0 && station.Burn == 0,
            "One Wood should last for only five seconds of canning, including on a long tick.");
        SafeTick(world, 3);
        Require(station.Progress == 5 && station.Inventory.Count == 0, "Without fire the batch must keep its place.");
        station.Burner.Add("charcoal", 1);
        SafeTick(world, 1);
        var saved = world.Serialize();
        SafeTick(world, 14);
        world.Deserialize(saved);
        var restored = world.Find(station.Id)!;
        Require(restored.Progress == 6 && restored.Burn == 9 && restored.Burner!.Count == 0, "The half-made batch and remaining Charcoal must survive a load.");
        SafeTick(world, 4);
        Require(restored.Inventory["canned_meat_stew"] == 1 && restored.Burn == 5, "Resuming should use only the four remaining seconds and keep the rest of the fire.");
    }

    /// <summary>
    /// Asking a furnace that produces iron for steak leaves what it produces as it is: it sears the steak asked for, then goes back to iron.
    /// A batch leaves the count as it starts, and producing Nothing the furnace stops.
    /// </summary>
    private static void CheckStationGoesBackToWhatItProducesAfterTheBatchesAsked(GameData data) {
        var world = EmptyWorld(data);
        var furnace = world.Add(ThingKind.Furnace, new Vector2(20, 20));
        world.SetRecipe(furnace, "iron_bar");
        world.Player = furnace.Pos + Vector2.One;
        Give(world, "raw_meat", 2); Give(world, "coal", 1);
        world.QueueBatch(furnace, "burnt_steak");
        Require(furnace.Keep == "iron_bar" && world.Waiting(furnace, "burnt_steak") == 1 && furnace.Inventory["raw_meat"] == 2 && furnace.Burner!["coal"] == 1,
            "asking for steak should load a batch with one fuel and leave the furnace producing iron");
        world.Tick(.1f);
        Require(furnace.Processing && world.Waiting(furnace, "burnt_steak") == 0, "a batch should leave the count as it starts");
        world.Unqueue(furnace, "burnt_steak", 1);
        Require(furnace.Processing && furnace.Recipe == "burnt_steak", "taking batches off should leave the one in progress");
        SafeTick(world, data.Recipes["burnt_steak"].Seconds + 1, until: () => furnace.Recipe == "iron_bar" && furnace.Inventory["burnt_steak"] > 0);
        Require(furnace.Recipe == "iron_bar" && furnace.Inventory["burnt_steak"] > 0, "with the batch asked for done, the furnace should go back to iron");
        world.SetRecipe(furnace, "");
        Require(furnace.Recipe == "" && world.Selected(furnace) == "iron_bar", "producing Nothing the furnace should stop");
    }

    /// <summary>A station starts no batch while its slots hold something another recipe left, as a hauler's late delivery can; taking it out lets the station go on.</summary>
    private static void CheckStationWaitsWhileAnotherRecipesGoodsSitInItsSlots(GameData data) {
        var world = EmptyWorld(data);
        var furnace = world.Add(ThingKind.Furnace, new Vector2(20, 20));
        world.SetRecipe(furnace, "iron_bar");
        world.Player = furnace.Pos + Vector2.One;
        Give(world, "iron_ore", 2); Give(world, "coal", 2);
        world.LoadInput(furnace, "iron_ore", 2); world.LoadFuel(furnace, "coal", 2);
        furnace.Inventory.Add("burnt_steak", 1);
        SafeTick(world, data.Recipes["iron_bar"].Seconds + 1);
        Require(!furnace.Processing && furnace.Inventory["iron_bar"] == 0 && furnace.Inventory["iron_ore"] == 2, "a furnace on iron should start nothing while a steak sits in its slots");
        world.Collect(furnace);
        SafeTick(world, data.Recipes["iron_bar"].Seconds + 1, until: () => furnace.Inventory["iron_bar"] > 0);
        Require(world.Backpack["burnt_steak"] == 1 && furnace.Inventory["iron_bar"] == 1, "with the steak taken out the furnace should smelt its iron");
    }

    /// <summary>
    /// A station counts batches of one recipe: asking for another is refused while a batch is worked.
    /// Once it is done, asking drops the batches still waiting and empties the station's boxes into the backpack, unless the backpack has no room.
    /// </summary>
    private static void CheckStationTurnsToAnotherRecipeOnlyWhenFree(GameData data) {
        var world = EmptyWorld(data);
        var furnace = world.Add(ThingKind.Furnace, new Vector2(20, 20));
        world.SetRecipe(furnace, "");
        world.Player = furnace.Pos + Vector2.One;
        // Ore for one of the two batches, so the second waits.
        Give(world, "tin_ore", 2); Give(world, "coal", 2); Give(world, "wood", 2);
        world.QueueBatch(furnace, "tin_bar", 2);
        world.Tick(.1f);
        world.QueueBatch(furnace, "charcoal");
        Require(world.SwitchBlock(furnace, "charcoal") != null && furnace.Recipe == "tin_bar" && world.Waiting(furnace, "tin_bar") == 1 && world.Backpack["wood"] == 2,
            "asking for another recipe while a batch is worked should change nothing");
        world.QueueBatch(furnace, "tin_bar");
        Require(world.Waiting(furnace, "tin_bar") == 2, "more batches of the recipe being worked should still count up");
        SafeTick(world, data.Recipes["tin_bar"].Seconds + 1);
        Require(!furnace.Processing && furnace.Inventory["tin_bar"] == 1 && world.Waiting(furnace, "tin_bar") == 2, "the furnace should stand with its bar and two batches waiting for ore");
        world.QueueBatch(furnace, "charcoal");
        Require(furnace.Recipe == "charcoal" && world.Waiting(furnace, "charcoal") == 1 && world.Waiting(furnace, "tin_bar") == 0 && furnace.Keep == "",
            "asking for another recipe between batches should turn the station to it and drop the batches that waited, and leave what workers produce as it was");
        Require(world.Backpack["tin_bar"] == 1 && furnace.Inventory["tin_bar"] == 0 && furnace.Inventory["wood"] == 2 && furnace.Burner!["coal"] == 1,
            "turning to another recipe should take the boxes' contents into the backpack and load the new batch with a fuel");
        // Stone in every free slot leaves no room for the furnace's wood.
        Give(world, "stone", world.Backpack.Slots * world.Backpack.StackOf("stone"));
        world.QueueBatch(furnace, "iron_bar");
        Require(world.SwitchBlock(furnace, "iron_bar") != null && furnace.Recipe == "charcoal" && world.Waiting(furnace, "charcoal") == 1 && furnace.Inventory["wood"] == 2,
            "with no room in the backpack for what its boxes hold the station should stay on its recipe");
        // Make room for the returned wood in a stack and bring coal to queue the new batch.
        Drop(world, "stone", world.Backpack.StackOf("stone") * 2); Give(world, "wood", 1); Give(world, "coal", 1);
        world.QueueBatch(furnace, "iron_bar");
        // Craft adds one coal for iron, leaving the compatible spare in place.
        Require(furnace.Recipe == "iron_bar" && world.Backpack["wood"] == 3 && world.Backpack["coal"] == 0 && furnace.Burner!["coal"] == 2,
            "The furnace should return the wood to its stack and take the coal for iron.");
    }

    /// <summary>A station just built produces Nothing for its workers, and its page shows the first recipe of its board.</summary>
    private static void CheckANewStationProducesNothing(GameData data) {
        var world = EmptyWorld(data);
        var bench = world.Add(ThingKind.Bench, new Vector2(24, 20));
        Require(bench.Keep == "" && bench.Recipe == "" && world.Selected(bench) == "torch", "a new bench should produce Nothing and be on the first recipe of its board, the torch");
    }

    /// <summary>
    /// Setting what a furnace produces while the player's iron batches wait keeps them: the furnace smelts them first, then turns to the recipe it produces.
    /// Asking for batches leaves what it produces as it is.
    /// </summary>
    private static void CheckProducingAnotherRecipeWaitsForTheBatchesAskedFirst(GameData data) {
        var world = EmptyWorld(data);
        var furnace = world.Add(ThingKind.Furnace, new Vector2(20, 20));
        world.Player = furnace.Pos + Vector2.One;
        Give(world, "iron_ore", 4); Give(world, "coal", 2);
        world.QueueBatch(furnace, "iron_bar");
        world.SetRecipe(furnace, "tin_bar");
        Require(furnace.Keep == "tin_bar" && furnace.Recipe == "iron_bar" && world.Waiting(furnace, "iron_bar") >= 1,
            "setting tin while iron batches wait should keep the batches and the furnace on iron");
        world.QueueBatch(furnace, "iron_bar");
        Require(furnace.Keep == "tin_bar", "asking for more iron should leave the furnace producing tin");
        CompleteBatches(world, furnace, "iron_bar", 2);
        Require(furnace.Recipe == "tin_bar" && world.Waiting(furnace, "iron_bar") == 0, "once its iron batches are done the furnace should turn to tin");
    }

    /// <summary>
    /// Setting what a furnace produces while it works a batch and holds ore for another is taken at once:
    /// it finishes its batch, starts no tin while the iron is in its slots, and smelts tin once they are emptied.
    /// </summary>
    private static void CheckProducingAnotherRecipeWaitsForLeftoversToGo(GameData data) {
        var world = EmptyWorld(data);
        var furnace = world.Add(ThingKind.Furnace, new Vector2(20, 20));
        world.Player = furnace.Pos + Vector2.One;
        world.SetRecipe(furnace, "iron_bar");
        Give(world, "iron_ore", 4); Give(world, "coal", 3); world.LoadInput(furnace, "iron_ore", 4); world.LoadFuel(furnace, "coal", 3);
        world.Tick(.1f);
        Require(furnace.Processing && furnace.Making == "iron_bar", "the furnace should be smelting iron");
        world.SetRecipe(furnace, "tin_bar");
        Require(furnace.Keep == "tin_bar" && furnace.Making == "iron_bar", "setting tin mid-batch should be taken while the iron batch goes on");
        Give(world, "tin_ore", 2); world.LoadInput(furnace, "tin_ore", 2);
        SafeTick(world, data.Recipes["iron_bar"].Seconds * 3);
        Require(furnace.Inventory["iron_bar"] == 1 && furnace.Inventory["tin_bar"] == 0 && furnace.Inventory["iron_ore"] == 2,
            "the furnace should finish its iron and start no tin while iron and its ore are in its slots");
        world.Collect(furnace);
        world.Transfer(furnace.Inventory, world.Backpack, "iron_ore", 2);
        SafeTick(world, data.Recipes["tin_bar"].Seconds + 1, until: () => furnace.Inventory["tin_bar"] > 0);
        Require(furnace.Inventory["tin_bar"] == 1, "with the iron taken out the furnace should smelt tin");
    }

    /// <summary>A station set to produce Nothing with no batches waiting stays on the recipe it was producing, and produces nothing more.</summary>
    private static void CheckProducingNothingLeavesTheStationOnItsRecipe(GameData data) {
        var world = EmptyWorld(data);
        var furnace = world.Add(ThingKind.Furnace, new Vector2(20, 20));
        world.Player = furnace.Pos + Vector2.One;
        world.SetRecipe(furnace, "tin_bar");
        world.SetRecipe(furnace, "");
        Require(furnace.Keep == "" && furnace.Recipe == "" && world.Selected(furnace) == "tin_bar", "producing Nothing should leave the furnace on tin, with nothing to make");
    }

    /// <summary>A turn to another recipe takes the fuel out of the fuel slot too, into the backpack; what a batch burned is gone.</summary>
    private static void CheckTurningToAnotherRecipeTakesTheFuelOut(GameData data) {
        var world = EmptyWorld(data);
        var furnace = world.Add(ThingKind.Furnace, new Vector2(20, 20));
        world.SetRecipe(furnace, "");
        world.Player = furnace.Pos + Vector2.One;
        // Two logs go into the batch, two fuel it and two more wait in the fuel slot.
        Give(world, "wood", 6);
        world.QueueBatch(furnace, "charcoal"); world.LoadFuel(furnace, "wood", 2);
        SafeTick(world, data.Recipes["charcoal"].Seconds + 1, until: () => furnace.Inventory["charcoal"] > 0);
        Require(furnace.Inventory["charcoal"] == 1 && furnace.Burner!["wood"] == 2, "the second log should still be burning with two logs left in the fuel slot");
        world.QueueBatch(furnace, "iron_bar");
        Require(furnace.Recipe != "iron_bar" && furnace.Burner!["wood"] == 0 && world.Backpack["wood"] == 2 && furnace.Burn > 0,
            "A switch to iron should give back only the spare wood and wait for the fire to die.");
        SafeTick(world, 2);
        world.QueueBatch(furnace, "iron_bar");
        Require(furnace.Recipe == "iron_bar" && furnace.Burn == 0, "The switch to iron should work once the wood burns out.");
    }

    /// <summary>A turn from the steel pickaxe to the steel shovel keeps the steel parts and wood parts in the bench's slots, and takes none from the backpack.</summary>
    private static void CheckTurningKeepsTheInputsTheNewRecipeUses(GameData data) {
        var world = EmptyWorld(data);
        var bench = world.Add(ThingKind.Bench, new Vector2(20, 20));
        world.Player = bench.Pos + new Vector2(1.2f, 0);
        Give(world, "steel_parts", 4); Give(world, "wood_parts", 2);
        world.QueueBatch(bench, "steel_pick");
        world.QueueBatch(bench, "steel_shovel");
        Require(bench.Recipe == "steel_shovel" && world.Waiting(bench, "steel_pick") == 0 && world.Waiting(bench, "steel_shovel") == 1,
            "a double-click on the shovel should turn the bench from the pickaxe to it");
        Require(bench.Inventory["steel_parts"] == 2 && bench.Inventory["wood_parts"] == 1 && world.Backpack["steel_parts"] == 2 && world.Backpack["wood_parts"] == 1,
            "the pickaxe's steel parts and wood parts should stay in the bench for the shovel, with nothing more loaded");
    }

    /// <summary>
    /// After a steel pickaxe with a wood part to spare, a turn to the bucket keeps that wood part and loads the rest of the bucket from the backpack.
    /// The pickaxe made goes to the backpack, and so does planks the bucket does not use.
    /// </summary>
    private static void CheckTurningSendsTheProductAndUnusedInputsToTheBackpack(GameData data) {
        var world = EmptyWorld(data);
        var bench = world.Add(ThingKind.Bench, new Vector2(20, 20));
        world.Player = bench.Pos + new Vector2(1.2f, 0);
        Give(world, "wood_hammer", 1); world.SlotTool(bench, "wood_hammer");
        Give(world, "steel_parts", 3); Give(world, "wood_parts", 2); Give(world, "steel_sheet", 3); Give(world, "planks", 1);
        world.QueueBatch(bench, "steel_pick"); world.LoadInput(bench, "wood_parts", 1);
        CompleteBatches(world, bench, "steel_pick", 1);
        // Planks the bucket has no use for, left as a hauler's late delivery would.
        bench.Inventory.Add("planks", 1); Drop(world, "planks", 1);
        world.QueueBatch(bench, Bucket.Item);
        Require(bench.Recipe == Bucket.Item && bench.Inventory["wood_parts"] == 1 && world.Backpack["wood_parts"] == 0,
            "the wood part left after the pickaxe should stay in the bench for the bucket");
        Require(bench.Inventory["steel_parts"] == 1 && bench.Inventory["steel_sheet"] == 3 && world.Backpack["steel_parts"] == 0 && world.Backpack["steel_sheet"] == 0,
            "what the bucket still lacks should load from the backpack");
        Require(world.Backpack["steel_pick"] == 1 && bench.Inventory["steel_pick"] == 0 && world.Backpack["planks"] == 1 && bench.Inventory["planks"] == 0,
            "the pickaxe made and the planks the bucket does not use should go to the backpack");
    }

    /// <summary>
    /// Wood parts go to the backpack when the bench turns to Wooden mallets, which use those parts.
    /// The turn is refused when the backpack is full.
    /// </summary>
    private static void CheckTurningSendsTheOldProductOutEvenWhereTheNewRecipeUsesIt(GameData data) {
        var world = EmptyWorld(data);
        var bench = world.Add(ThingKind.Bench, new Vector2(20, 20));
        world.Player = bench.Pos + new Vector2(1.2f, 0);
        Give(world, "stone_chisel", 1); Give(world, "wood", 1);
        world.QueueBatch(bench, "wood_parts");
        CompleteBatches(world, bench, "wood_parts", 2);
        // Stone in every free slot leaves no room for the Wood parts.
        Give(world, "stone", world.Backpack.Slots * world.Backpack.StackOf("stone"));
        world.QueueBatch(bench, "wood_hammer");
        Require(world.SwitchBlock(bench, "wood_hammer") != null && bench.Recipe != "wood_hammer" && bench.Inventory["wood_parts"] == 2,
            "a turn to Wooden mallets should be refused while the backpack has no room for the Wood parts the bench made");
    }

    /// <summary>
    /// A move by hand into a bench on Wood parts takes wood, which it uses, and Wood parts, which it makes, up to a stack; it refuses stone with the reason.
    /// A furnace's fuel slot takes the fuel its recipe burns, and its input slots refuse it.
    /// </summary>
    private static void CheckAStationTakesByHandOnlyWhatItsRecipeUsesOrMakes(GameData data) {
        var world = EmptyWorld(data);
        var bench = world.Add(ThingKind.Bench, new Vector2(20, 20));
        world.Player = bench.Pos + new Vector2(1.2f, 0);
        world.SetRecipe(bench, "wood_parts");
        Give(world, "wood", 1); Give(world, "wood_parts", 70); Give(world, "stone", 1);
        string message = ""; world.Notify = text => message = text;
        Require(world.Transfer(world.Backpack, bench.Inventory, "wood", 1) == 1, "a bench on Wood parts should take wood by hand");
        Require(world.Transfer(world.Backpack, bench.Inventory, "wood_parts", 70) == 64 && bench.Inventory["wood_parts"] == 64,
            "a bench on Wood parts should take Wood parts by hand, up to a stack");
        Require(world.Transfer(world.Backpack, bench.Inventory, "stone", 1) == 0 && bench.Inventory["stone"] == 0 && message == "Stone is not used by what this station makes.",
            $"a bench on Wood parts should refuse stone by hand and say why, not \"{message}\"");
        var furnace = world.Add(ThingKind.Furnace, new Vector2(24, 20));
        world.Player = furnace.Pos + new Vector2(1.2f, 0);
        world.SetRecipe(furnace, "iron_bar");
        Give(world, "coal", 2);
        Require(world.Transfer(world.Backpack, furnace.Burner!, "coal", 1) == 1, "a furnace on iron should take coal in its fuel slot by hand");
        Require(world.Transfer(world.Backpack, furnace.Inventory, "coal", 1) == 0 && furnace.Inventory["coal"] == 0, "a furnace on iron should refuse coal in its input slots");
    }

    private static void CheckABenchTakesBackTheSteelBarrelItMakes(GameData data) {
        var world = EmptyWorld(data);
        var bench = world.Add(ThingKind.Bench, new Vector2(20, 20));
        world.Player = bench.Pos + new Vector2(1.2f, 0);
        world.SetRecipe(bench, Barrel.Item);
        Give(world, Barrel.Item, 1);
        string message = ""; world.Notify = text => message = text;
        Require(world.Transfer(world.Backpack, bench.Inventory, Barrel.Item, 1) == 1 && bench.Inventory[Barrel.Item] == 1,
            $"a bench making steel barrels should take one back into its output slot by hand, not say \"{message}\"");
    }

    /// <summary>Two bellows workers each hold a load nothing takes; the one at the bellows still counts, so only one pumps.</summary>
    private static void CheckOnlyOneWorkerHoldingALoadPumpsTheBellows(GameData data) {
        var world = EmptyWorld(data);
        var forge = world.Add(ThingKind.Reinforced, new Vector2(20, 20));
        forge.Inventory.Add("iron_bar", 20); forge.Inventory.Add("coal", 20); forge.Burner!.Add("coal", 10);
        var first = Staff(world, forge, JobKind.Bellows);
        var second = Staff(world, forge, JobKind.Bellows);
        first.Bag.Add("leaves", 4); second.Bag.Add("leaves", 4);
        for (int i = 0; i < 40; i++) {
            world.Tick(.25f);
            Require(world.Workers.Count(w => w.WorkState == WorkerWorkState.Pumping) <= 1, "only one worker holding a load should pump the bellows at a time");
        }
        Require(world.Workers.Count(w => w.WorkState == WorkerWorkState.Pumping) == 1, "one worker holding a load nothing takes should pump the bellows");
    }

    /// <summary>A turn from jam to stew at the cooking table keeps the wood in its fuel slot, which stew burns too, and takes the crushed berries out.</summary>
    private static void CheckTurningKeepsFuelTheNewRecipeBurns(GameData data) {
        var world = EmptyWorld(data);
        var table = world.Add(ThingKind.Cooktable, new Vector2(20, 20));
        world.Player = table.Pos + new Vector2(1.2f, 0);
        Give(world, "crushed_berries", 2); Give(world, "wood", 8); Give(world, "raw_meat", 1);
        world.QueueBatch(table, "berry_jam");
        Require(table.Burner!["wood"] == 3, "Craft should load three logs for a twelve-second batch of jam.");
        world.QueueBatch(table, "meat_stew");
        Require(table.Recipe == "meat_stew" && table.Burner!["wood"] == 6 && world.Backpack["wood"] == 2,
            "Craft should load three more logs for stew regardless of the spare wood");
        Require(world.Backpack["crushed_berries"] == 2 && table.Inventory["crushed_berries"] == 0 && table.Inventory["raw_meat"] == 1,
            "the crushed berries should go to the backpack and the meat load in");
    }

    /// <summary>A station producing Nothing that has run out of batches stays on the recipe asked for last: more of it counts up and leaves its slots alone, even with a full backpack.</summary>
    private static void CheckIdleStationStaysOnTheRecipeAskedLast(GameData data) {
        var world = EmptyWorld(data);
        var furnace = world.Add(ThingKind.Furnace, new Vector2(20, 20));
        world.SetRecipe(furnace, "");
        world.Player = furnace.Pos + Vector2.One;
        Give(world, "tin_ore", 2); Give(world, "coal", 1);
        world.QueueBatch(furnace, "tin_bar");
        SafeTick(world, data.Recipes["tin_bar"].Seconds + 1, until: () => furnace.Recipe == "" && furnace.Inventory["tin_bar"] > 0);
        Require(furnace.Recipe == "" && furnace.Inventory["tin_bar"] == 1, "the furnace should stand idle with its bar once the batch asked for is done");
        Give(world, "stone", world.Backpack.Slots * world.Backpack.StackOf("stone"));
        world.QueueBatch(furnace, "tin_bar");
        Require(world.Waiting(furnace, "tin_bar") == 1 && furnace.Inventory["tin_bar"] == 1 && world.Backpack["tin_bar"] == 0,
            "asking again for the recipe made last should count up and leave the bar in its slot, with no room asked of the backpack");
        world.QueueBatch(furnace, "charcoal");
        Require(world.SwitchBlock(furnace, "charcoal") != null && world.Waiting(furnace, "tin_bar") == 1, "another recipe should still be refused while the backpack has no room for the bar");
    }

    /// <summary>A double-click loads a whole batch and one fuel from the backpack, whatever the station already holds.</summary>
    private static void CheckDoubleClickLoadsAWholeBatchOnTopOfWhatIsThere(GameData data) {
        var world = EmptyWorld(data);
        var furnace = world.Add(ThingKind.Furnace, new Vector2(20, 20));
        world.Player = furnace.Pos + Vector2.One;
        Give(world, "tin_ore", 3); Give(world, "coal", 2);
        world.SetRecipe(furnace, "tin_bar");
        world.LoadInput(furnace, "tin_ore", 1); world.LoadFuel(furnace, "coal", 1);
        world.QueueBatch(furnace, "tin_bar");
        Require(furnace.Inventory["tin_ore"] == 3 && furnace.Burner!["coal"] == 2 && world.Backpack["tin_ore"] == 0 && world.Backpack["coal"] == 0,
            "a double-click should load a whole batch of inputs and one fuel on top of what the station holds");
    }

    /// <summary>Asking for several batches at once loads inputs and a fuel for each, and only for the batches the count still has room for.</summary>
    private static void CheckQueuingSeveralBatchesLoadsEachOfThem(GameData data) {
        var world = EmptyWorld(data);
        var furnace = world.Add(ThingKind.Furnace, new Vector2(20, 20));
        world.Player = furnace.Pos + Vector2.One;
        Give(world, "tin_ore", 12); Give(world, "coal", 7);
        world.QueueBatch(furnace, "tin_bar", 5);
        Require(world.Waiting(furnace, "tin_bar") == 5 && furnace.Inventory["tin_ore"] == 10 && furnace.Burner!["coal"] == 5
            && world.Backpack["tin_ore"] == 2 && world.Backpack["coal"] == 2,
            "asking for 5 batches should load 5 batches of inputs and 5 fuel");
        // 92 more take the last ore and coal from the backpack: 12 ore and 7 coal are in the furnace.
        world.QueueBatch(furnace, "tin_bar", 92);
        Give(world, "tin_ore", 8); Give(world, "coal", 3);
        world.QueueBatch(furnace, "tin_bar", 5);
        Require(world.Waiting(furnace, "tin_bar") == 99 && furnace.Inventory["tin_ore"] == 16 && furnace.Burner!["coal"] == 9,
            "asking for 5 batches with room for 2 should load only 2 batches of inputs and 2 fuel");
    }

    private static void CheckFurnacesBurnOneFuelAndWaitForSteelHeat(GameData data) {
        var world = EmptyWorld(data);
        var basic = world.Add(ThingKind.Furnace, new Vector2(10, 10));
        Require(basic.Burner != null, "basic furnace should have its own fuel slot");
        world.SetRecipe(basic, "iron_bar");
        Require(world.FuelBlock(basic, "wood") == "The Iron bar recipe burns coal or charcoal."
            && world.FuelBlock(basic, "coal") == null && world.FuelBlock(basic, "charcoal") == null,
            "the Iron bar recipe should burn coal or charcoal and say so when it refuses wood");
        world.SetRecipe(basic, "burnt_steak");
        Require(world.FuelBlock(basic, "wood") == null && !world.BatchCost(basic).ContainsKey("wood"),
            "searing meat should burn wood, which does not count as an ingredient");
        basic.Burner!.Add("coal", 4);
        Require(world.FuelOf(basic) == "coal" && world.FuelBlock(basic, "wood") != null,
                "basic furnace should burn the coal in its fuel slot and take one kind of fuel at a time");

        var reinforced = world.Add(ThingKind.Reinforced, new Vector2(15, 10));
        world.SetRecipe(reinforced, "steel_bar");
        reinforced.Burner!.Add("charcoal", 4); // Even malformed or edited state must not make charcoal a steel fuel.
        Require(world.FuelOf(reinforced) == null && world.FuelBlock(reinforced, "wood") != null && world.FuelBlock(reinforced, "charcoal") != null,
                "the reinforced furnace should only ever burn coal, even with other fuel in its slot");
        reinforced.Burner.Remove("charcoal", 4);
        var steelCost = world.BatchCost(reinforced);
        Require(steelCost["coal"] == 2, "a steel batch should need two coal");
        Require(steelCost["iron_bar"] == 2, "a steel batch should need two iron bars");
        Require(steelCost.Count == 2, "a steel batch should need nothing else");
        reinforced.Inventory.Add("iron_bar", 2);
        reinforced.Inventory.Add("coal", 2);
        world.Player = reinforced.Pos;
        reinforced.Heat = 100;
        SafeTick(world, Step);
        Require(!reinforced.Processing && reinforced.Inventory["iron_bar"] == 2,
                "a steel batch must wait for fuel in the fuel slot, even with coal among its ingredients");
        reinforced.Heat = 0;
        reinforced.Burner!.Add("coal", 1);
        SafeTick(world, 12);
        Require(!reinforced.Processing, "the reinforced furnace must not start a steel batch while below the steel heat");
        Require(reinforced.Progress == 0, "the reinforced furnace must make no progress while below the steel heat");
        Require(reinforced.Inventory["iron_bar"] == 2, "the reinforced furnace must keep the batch's iron bars while below the steel heat");
        Require(reinforced.Inventory["coal"] == 2, "the reinforced furnace must keep the batch's coal while below the steel heat");
        Require(reinforced.Burner["coal"] == 0 && reinforced.Burn == 3, "The first coal must keep burning below steel heat.");
        reinforced.Heat = 100;
        SafeTick(world, Step);
        Require(reinforced.Processing, "once hot enough, the reinforced furnace should start the batch");
        Require(reinforced.Inventory["iron_bar"] == 0, "once hot enough, the reinforced furnace should consume the batch's iron bars");
        Require(reinforced.Inventory["coal"] == 0, "once hot enough, the reinforced furnace should consume the batch's coal");
        Require(reinforced.Burner["coal"] == 0, "Heating up should draw no extra coal.");
        reinforced.Burner.Add("coal", 3);
        SafeTick(world, 30);
        Require(reinforced.Processing, "a cooled forge should keep its batch running");
        Require(reinforced.Progress < data.Recipes["steel_bar"].Seconds,
            "a cooled forge's steel batch should stop progressing");
        Require(reinforced.Burner["coal"] == 1, "a cooled forge should keep burning coal from its fuel slot");
    }

    /// <summary>The anvil's edge is 0.45 m from its middle and the reinforced furnace's 0.8 m.</summary>
    private static void CheckPlayerWorksAStationOnlyWithinAMetreOfItsEdge(GameData data) {
        var world = EmptyWorld(data);
        var anvil = world.Add(ThingKind.Anvil, new Vector2(10, 10));
        SlotPlainestTools(world, anvil);
        world.Player = anvil.Pos + new Vector2(1.6f, 0);
        Give(world, "steel_bar", 3); world.QueueBatch(anvil, "steel_parts", 3);
        for (int i = 0; i < 4; i++) world.Tick(.25f);
        Require(!anvil.Processing, "a player standing 1.15 m from the anvil's edge must not hammer it");
        world.Player = anvil.Pos + new Vector2(1.35f, 0);
        for (int i = 0; i < 4 && (!anvil.Processing || anvil.Progress <= 0); i++) world.Tick(.25f);
        Require(anvil.Processing && anvil.Progress > 0, "a player standing 0.9 m from the anvil's edge should hammer it");

        var forge = world.Add(ThingKind.Reinforced, new Vector2(20, 10));
        world.Player = forge.Pos + new Vector2(1.95f, 0);
        world.Pump(forge);
        Require(forge.Heat == 0, "a player 1.15 m from the furnace's edge must not pump its bellows");
        world.Player = forge.Pos + new Vector2(1.7f, 0);
        world.Pump(forge);
        Require(forge.Heat > 0, "a player 0.9 m from the furnace's edge should pump its bellows");
    }

    private static void CheckAnvilNeedsHammering(GameData data) {
        var world = EmptyWorld(data);
        var anvil = world.Add(ThingKind.Anvil, new Vector2(10, 10));
        SlotPlainestTools(world, anvil);
        world.Player = anvil.Pos + new Vector2(1.2f, 0);
        Give(world, "steel_bar", 3); world.QueueBatch(anvil, "steel_parts", 3);
        for (int i = 0; i < 8; i++) { world.MovePlayer(new Vector2(i % 2 == 0 ? .1f : -.1f, 0)); world.Tick(.25f); }
        Require(!anvil.Processing && anvil.Inventory["steel_bar"] == 3, "an anvil must not start while the player only walks past it");
        world.Tick(.25f);
        Require(anvil.Processing && anvil.Progress > 0, "a player standing at the anvil should hammer the batch");
        float progress = anvil.Progress;
        world.Player = anvil.Pos + new Vector2(1.2f, 0);
        for (int i = 0; i < 4; i++) { world.Gather(anvil, .25f); world.Tick(.25f); }
        Require(anvil.Progress == progress, "a busy player must not advance the anvil");

        // A paid smith stays to hammer a running batch; one on strike beside the anvil does not count.
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, new Vector2(24, 10)));
        chest.Inventory.Add("steel_bar", 6);
        var worker = AddWorker(world, anvil.Pos + Vector2.One);
        world.Assign(worker, anvil);
        world.Player = new Vector2(30, 30);
        worker.WageDebt = 8;
        SafeTick(world, 1);
        Require(anvil.Progress == progress, "a striking worker next to the anvil must not advance it");
        worker.WageDebt = 0;
        SafeTick(world, 1, until: () => worker.WorkState == WorkerWorkState.Hammering && anvil.Progress > progress);
        Require(worker.WorkState == WorkerWorkState.Hammering && anvil.Progress > progress, "a lone smith should hammer the running batch before fetching the next load");
        // The smith hammers what the anvil holds, brings the bars left in the chest, hammers those, and only then has parts to carry out.
        Work(world, 120, () => chest.Inventory["steel_parts"] >= 1);
        Require(chest.Inventory["steel_parts"] >= 1, "a worker hammering at the anvil should finish the batches and store the parts");
    }

    /// <summary>A player starts the batch they queued and leaves the next one, which only has the hard hat, to a smith.</summary>
    private static void CheckPlayerStartsOnlyQueuedBatches(GameData data) {
        var world = EmptyWorld(data);
        var anvil = world.Add(ThingKind.Anvil, new Vector2(10, 10));
        world.SetRecipe(anvil, "steel_parts");
        SlotPlainestTools(world, anvil);
        world.Player = anvil.Pos + new Vector2(1.2f, 0);
        Give(world, "steel_bar", 2);
        world.QueueBatch(anvil, "steel_parts"); world.LoadInput(anvil, "steel_bar", 1);
        SafeTick(world, data.Recipes["steel_parts"].Seconds * 3);
        Require(anvil.Inventory["steel_parts"] == 1 && anvil.Inventory["steel_bar"] == 1 && !anvil.Processing && anvil.Keep == "steel_parts",
            "a player standing at the anvil should hammer the batch they queued and leave the bar for the hard hat alone");
        var smith = AddWorker(world, anvil.Pos + Vector2.One);
        world.Assign(smith, anvil);
        Work(world, 30, () => anvil.Inventory["steel_parts"] == 2);
        Require(anvil.Inventory["steel_parts"] == 2, $"a smith should hammer the hard-hat batch: status={smith.Status}, state={smith.WorkState}");
    }

    /// <summary>A player with a hammer can finish a batch a smith left under way, without starting the next one.</summary>
    private static void CheckPlayerFinishesTheWorkersAnvilBatchWithACarriedHammer(GameData data) {
        var world = EmptyWorld(data);
        var anvil = CraftingSteps.PausedMarkedAnvilBatch(world, new Vector2(10, 10));
        world.Player = anvil.Pos + new Vector2(1.2f, 0);
        Give(world, "steel_hammer", 1);
        SafeTick(world, data.Recipes["steel_parts"].Seconds * 2);
        Require(anvil.Inventory["steel_parts"] == 1, "the player should finish the smith's batch with the hammer in their backpack");
        Require(!anvil.Processing && anvil.Inventory["steel_bar"] == 1 && anvil.Keep == "steel_parts",
            "standing there after the batch finishes should leave the marked recipe and its next bar alone");
    }

    /// <summary>A player can discard a worker's paused batch without returning its spent bar or cancelling future work.</summary>
    private static void CheckCancelDiscardsAWorkerBatchButKeepsTheQueueAndMark(GameData data) {
        var world = EmptyWorld(data);
        var anvil = CraftingSteps.PausedMarkedAnvilBatch(world, new Vector2(10, 10));
        world.Player = anvil.Pos + new Vector2(1.2f, 0);
        Give(world, "steel_bar", 2);
        world.QueueBatch(anvil, "steel_parts");
        float progress = anvil.Progress;
        SafeTick(world, 1);
        Require(anvil.Progress == progress, "with no hammer the player should leave the smith's batch paused");

        world.CancelBatch(anvil, anvil.BatchNumber);
        Require(!anvil.Processing && anvil.Progress == 0, "cancelling should clear the batch and its progress");
        Require(anvil.Inventory["steel_parts"] == 0 && world.Backpack["steel_bar"] == 1 && anvil.Inventory["steel_bar"] == 2,
            "the spent bar should stay lost and the unspent bars should stay where they were");
        Require(world.Waiting(anvil, "steel_parts") == 1 && anvil.Keep == "steel_parts",
            "the waiting batch and the hard hat should stay");
    }

    /// <summary>Fuel spent on a cancelled batch stays gone, and an old cancellation cannot cancel the batch that follows.</summary>
    private static void CheckCancelDoesNotRefundFuelOrDiscardTheNextBatch(GameData data) {
        var world = EmptyWorld(data);
        var furnace = world.Add(ThingKind.Furnace, new Vector2(20, 20));
        world.Player = furnace.Pos + Vector2.One;
        Give(world, "iron_ore", 4); Give(world, "coal", 2);
        world.QueueBatch(furnace, "iron_bar", 2);
        world.Tick(.25f);
        Require(furnace.Processing && furnace.Progress > 0, "the first furnace batch should have started");
        int first = furnace.BatchNumber;

        world.CancelBatch(furnace, first);
        Require(!furnace.Processing && furnace.Burner!["coal"] == 1 && furnace.Inventory["iron_ore"] == 2
            && world.Backpack["coal"] == 0 && world.Backpack["iron_ore"] == 0,
            "fuel and ore spent on the first batch should stay gone without touching what the next batch needs");
        world.Tick(.25f);
        Require(furnace.Processing && furnace.BatchNumber != first, "the next batch should start with its own number");
        world.CancelBatch(furnace, first);
        Require(furnace.Processing, "an old cancellation should leave the next batch in progress");

        CompleteBatches(world, furnace, "iron_bar", 1);
        Require(!furnace.Processing && furnace.Inventory["iron_bar"] == 1, "only the second batch should produce an iron bar");
    }

    /// <summary>A batch already made and waiting for output room is no longer cancellable, and its product and the next batch's ore stay.</summary>
    private static void CheckCancelLeavesAMadeBatchWaitingForRoom(GameData data) {
        var world = EmptyWorld(data);
        var furnace = world.Add(ThingKind.Furnace, new Vector2(20, 20));
        world.Player = furnace.Pos + Vector2.One;
        Give(world, "iron_ore", 4); Give(world, "coal", 2);
        world.QueueBatch(furnace, "iron_bar", 2);
        world.Tick(.25f);
        Require(furnace.Processing && furnace.Inventory["iron_ore"] == 2, "the first batch should start with the next batch's ore waiting");
        furnace.Inventory.Add("iron_bar", furnace.Inventory.SlotRoom("iron_bar"));
        int made = furnace.Inventory["iron_bar"];
        world.Tick(data.Recipes["iron_bar"].Seconds + 1);
        Require(furnace.Processing && furnace.Progress == data.Recipes["iron_bar"].Seconds && !world.Cancellable(furnace),
            "a made batch held by a full output slot should not be cancellable");

        world.CancelBatch(furnace, furnace.BatchNumber);
        Require(furnace.Processing && furnace.Inventory["iron_ore"] == 2 && furnace.Burner!["coal"] == 1 && furnace.Inventory["iron_bar"] == made,
            "cancelling should leave the made batch, the waiting ore and fuel, and the bars already made");
        Require(world.Transfer(furnace.Inventory, world.Backpack, "iron_bar", 1) == 1, "take one bar to make room");
        world.Tick(.25f);
        Require(furnace.Inventory["iron_bar"] == made, "the held batch should still put its bar out once there is room");
    }

    /// <summary>
    /// The anvil's recipes need a steel hammer, slotted or carried by the player working it, and run at its 1.8 times.
    /// Its slot refuses a wooden mallet, and a smith with no hammer slotted says what is missing.
    /// </summary>
    private static void CheckAnvilHammersOnlyWithASteelHammer(GameData data) {
        var world = EmptyWorld(data);
        var anvil = world.Add(ThingKind.Anvil, new Vector2(10, 10));
        world.Player = anvil.Pos + new Vector2(1.2f, 0);
        Give(world, "steel_bar", 2); world.QueueBatch(anvil, "steel_parts", 2);
        SafeTick(world, 2);
        Require(!anvil.Processing, "an anvil should not start without a hammer");
        Give(world, "wood_hammer", 1);
        Require(!world.SlotTool(anvil, "wood_hammer") && world.Backpack["wood_hammer"] == 1, "the anvil's hammer slot should refuse a wooden mallet");
        Require(world.Transfer(world.Backpack, anvil.Tools!, "wood_hammer", 1) == 0 && world.Backpack["wood_hammer"] == 1,
            "a move by hand should not put a wooden mallet into the anvil's hammer slot either");
        SafeTick(world, 2);
        Require(!anvil.Processing, "an anvil should not start with only a wooden mallet carried");
        Give(world, "steel_hammer", 1);
        SafeTick(world, 1);
        Require(anvil.Processing && MathF.Abs(anvil.Progress - 1.8f) < .1f, $"a player carrying a steel hammer should hammer at 1.8 times: progress={anvil.Progress:0.00} after a second");

        var worker = AddWorker(world, anvil.Pos + Vector2.One);
        world.Assign(worker, anvil);
        world.Player = new Vector2(30, 30);
        float progress = anvil.Progress;
        SafeTick(world, 1);
        Require(anvil.Progress == progress && worker.Status == "Needs a steel hammer in the anvil", $"a smith with no hammer slotted should wait and say so: status={worker.Status}");
        world.Player = anvil.Pos + new Vector2(1.2f, 0);
        Require(world.SlotTool(anvil, "steel_hammer"), "a steel hammer should fit the anvil's hammer slot");
        world.Player = new Vector2(30, 30);
        Work(world, 10, () => worker.WorkState == WorkerWorkState.Hammering && anvil.Progress > progress);
        Require(worker.WorkState == WorkerWorkState.Hammering && anvil.Progress > progress,
            $"a smith should hammer with the slotted steel hammer: status={worker.Status}, state={worker.WorkState}, progress={anvil.Progress:0.00}, processing={anvil.Processing}");
    }

    /// <summary>The anvil hammers one steel bar into two steel sheets and one tin bar into two tin sheets.</summary>
    private static void CheckAnvilHammersABarIntoTwoSheets(GameData data) {
        var world = EmptyWorld(data);
        var anvil = world.Add(ThingKind.Anvil, new Vector2(10, 10));
        SlotPlainestTools(world, anvil);
        world.Player = anvil.Pos + new Vector2(1.2f, 0);
        Give(world, "steel_bar", 1); Give(world, "tin_bar", 1);
        world.QueueBatch(anvil, "steel_sheet");
        CompleteBatches(world, anvil, "steel_sheet", 2);
        world.Collect(anvil);
        world.QueueBatch(anvil, "tin_sheet");
        CompleteBatches(world, anvil, "tin_sheet", 2);
        world.Collect(anvil);
        Require(world.Backpack["steel_sheet"] == 2 && world.Backpack["tin_sheet"] == 2 && world.Backpack["steel_bar"] == 0 && world.Backpack["tin_bar"] == 0,
            "the anvil should hammer each bar into two sheets of its metal");
    }

    /// <summary>An anvil nobody stands at does not start, and a guest who queues a batch there and stands at it hammers it.</summary>
    private static void CheckGuestStandingAtAnAnvilHammersIt(GameData data) {
        var (world, guest, _) = Hosted(data);
        var anvil = world.Add(ThingKind.Anvil, Terrain.Spawn + new Vector2(-6, 0));
        anvil.Inventory.Add("steel_bar", 1); SlotPlainestTools(world, anvil);
        world.Player = Terrain.Spawn + new Vector2(20, 0);
        FedPlayersTick(world, 1);
        Require(!anvil.Processing, "an anvil nobody stands at should not start");
        world.As(guest, () => { world.MoveTo(anvil.Pos + new Vector2(1, 0)); world.QueueBatch(anvil, "steel_parts"); });
        FedPlayersTick(world, data.Recipes["steel_parts"].Seconds + 1);
        Require(anvil.Inventory["steel_parts"] == 1, "a guest standing at an anvil should hammer it");
    }

    private static void CheckFinishedBatchWaitsForOutputRoom(GameData data) {
        var world = EmptyWorld(data);
        var furnace = world.Add(ThingKind.Furnace, new Vector2(10, 10));
        world.SetRecipe(furnace, "iron_bar");
        furnace.Inventory.Slots = 2;
        world.Player = furnace.Pos;
        Give(world, "iron_ore", 2);
        Give(world, "coal", 1);
        world.LoadBatch(furnace);
        world.Tick(.25f);
        Require(furnace.Processing && furnace.Inventory.Count == 0,
                "furnace should consume a valid batch before cooking begins");

        furnace.Inventory.Add("stone", 128);
        float cookSeconds = data.Recipes["iron_bar"].Seconds;
        world.Tick(cookSeconds + 1);
        Require(furnace.Processing, "a completed batch must stay pending when the station has no output capacity");
        Require(Math.Abs(furnace.Progress - cookSeconds) < .01f, "a pending batch must remain at full progress");
        Require(furnace.Inventory["iron_bar"] == 0, "a pending batch must not add output without capacity");

        furnace.Inventory.Remove("stone", 64);
        world.Tick(.25f);
        Require(!furnace.Processing, "pending output should finish the batch as soon as one slot becomes available");
        Require(furnace.Progress == 0, "pending output should reset the progress");
        Require(furnace.Inventory["iron_bar"] == 1, "pending output should be added exactly once");

        furnace.Inventory.Slots = 18; furnace.Inventory.Remove("stone", 64);
        furnace.Inventory.Add("iron_bar", furnace.Inventory.StackSize - 1);
        Give(world, "iron_ore", 2); Give(world, "coal", 1);
        world.LoadBatch(furnace);
        world.Tick(.25f); world.Tick(cookSeconds + 1);
        Require(furnace.Processing && furnace.Inventory["iron_bar"] == furnace.Inventory.StackSize,
                "a full one-stack output slot must hold the next batch at full progress");
        Require(world.LoadInput(furnace, "iron_ore", 999) == 0 && world.LoadInput(furnace, "stone", 1) == 0,
                "manual loading must reject empty backpacks and items the recipe does not use");
        Give(world, "iron_ore", 100);
        Require(world.LoadInput(furnace, "iron_ore", 999) == furnace.Inventory.StackSize && world.LoadInput(furnace, "iron_ore", 1) == 0,
                "an input slot must hold exactly one stack");
    }

    private static void CheckStationBatchesAndWhatItProducesSurviveALoad(GameData data) {
        var old = EmptyWorld(data);
        var anvil = old.Add(ThingKind.Anvil, new Vector2(10, 10));
        var furnace = old.Add(ThingKind.Furnace, new Vector2(14, 10));
        old.SetRecipe(furnace, "iron_bar");
        old.Player = furnace.Pos + Vector2.One;
        old.QueueBatch(furnace, "charcoal", 3);
        var loaded = EmptyWorld(data);
        loaded.Deserialize(old.Serialize());
        Require(loaded.Find(anvil.Id)!.Keep == "" && loaded.Find(anvil.Id)!.Recipe == "", "an anvil producing Nothing should load producing Nothing");
        var station = loaded.Find(furnace.Id)!;
        Require(loaded.Waiting(station, "charcoal") == 3 && station.Recipe == "charcoal" && station.Keep == "iron_bar",
            "a station should load with the batches asked of it, on their recipe, and what it produces after them");
    }

    /// <summary>A station saved part way through a batch loads still making it, with the batches asked of it waiting behind.</summary>
    private static void CheckStationLoadsMidBatchAndFinishesIt(GameData data) {
        var old = EmptyWorld(data);
        var furnace = old.Add(ThingKind.Furnace, new Vector2(14, 10));
        old.Player = furnace.Pos + Vector2.One;
        // Two batches take 4 wood, and 4 more burn under them.
        Give(old, "wood", 8);
        old.QueueBatch(furnace, "charcoal", 2);
        old.Tick(.1f);
        var loaded = EmptyWorld(data);
        loaded.Deserialize(old.Serialize());
        var station = loaded.Find(furnace.Id)!;
        Require(station.Processing && station.Recipe == "charcoal" && loaded.Waiting(station, "charcoal") == 1, "a station saved mid-batch should load making that batch with the other one waiting");
        SafeTick(loaded, data.Recipes["charcoal"].Seconds * 2 + 1, until: () => station.Inventory["charcoal"] >= 2);
        Require(station.Inventory["charcoal"] == 2 && !station.Processing, "the loaded batch should finish and the waiting one follow, with no wood left for a third");
    }

    private static void CheckHandCraftingNeedsChiselAndTakesTime(GameData data) {
        var world = EmptyWorld(data);
        Give(world, "wood", 5);
        Require(world.CraftBlock("torch")?.Contains("chisel") == true && !world.Craft("torch"), "wood crafting by hand needs a chisel");
        Require(world.CraftBlock("crate") != null && world.CraftBlock("steel_pick") != null, "crates and metal tools are bench work");
        Give(world, "stone", 2);
        Require(world.Craft("stone_chisel") && world.Backpack["stone"] == 0, "a stone chisel should need only 2 stone and take them at once");
        SafeTick(world, data.Recipes["stone_chisel"].Seconds - .5f);
        Require(world.Backpack["stone_chisel"] == 0, "hand crafting should take its time");
        SafeTick(world, 1, until: () => world.Backpack["stone_chisel"] > 0);
        Require(world.Backpack["stone_chisel"] == 1 && world.BestTool("chisel") == "stone_chisel", "the chisel should arrive once its time is up");
        Require(world.Backpack["wood"] == 5, "the check starts with five Wood");
        Require(world.Craft("torch"), "a torch should queue with a chisel");
        Require(world.Craft("wood_parts", 5) && world.Backpack["wood"] == 0, "queueing five wood parts should queue as many as the wood allows");
        Require(world.Crafting.Count == 2 && World.Waiting(world.Crafting, "wood_parts") == 2, "the queue should hold one entry per recipe with its count");
        for (int i = 0; i < 60 * data.Recipes["torch"].Seconds; i++) { world.MovePlayer(new Vector2(i % 2 == 0 ? .05f : -.05f, 0)); SafeTick(world, Step); }
        Require(world.Backpack["torch"] == 0 && world.CraftTime == 0, "crafting by hand should pause while the player walks");
        SafeTick(world, data.Recipes["torch"].Seconds + World.CraftSettle + .1f, until: () => world.Backpack["torch"] >= 1 && world.Making == "wood_parts");
        Require(world.Backpack["torch"] == 1 && world.Making == "wood_parts" && World.Waiting(world.Crafting, "wood_parts") == 1,
            "standing still should finish the torch and start the next recipe, one at a time");
        world.CancelCraft("wood_parts", 5);
        Require(world.Crafting.Count == 0 && world.Backpack["wood"] == 1, "taking batches off should return the waiting one's wood");
        Require(world.Making == "wood_parts", "the batch being made cannot be taken off");
        SafeTick(world, data.Recipes["wood_parts"].Seconds, until: () => world.Backpack["wood_parts"] >= 2);
        Require(world.Backpack["wood_parts"] == 2 && world.Making == "", "the started batch should finish");
        world.Craft("wood_parts");
        Drop(world, "stone_chisel", 1);
        SafeTick(world, 20);
        Require(world.Backpack["wood_parts"] == 2 && world.CraftRate == 0, "a queued recipe should wait while its tool is not carried");
        Give(world, "stone_chisel", 1);
        SafeTick(world, data.Recipes["wood_parts"].Seconds, until: () => world.Backpack["wood_parts"] >= 4);
        Require(world.Backpack["wood_parts"] == 4, "it should continue once the tool is back");
    }

    private static void CheckBenchWorksWithACarriedOrSlottedToolWhicheverIsFaster(GameData data) {
        var world = EmptyWorld(data);
        var bench = world.Add(ThingKind.Bench, new Vector2(10, 10));
        world.Player = bench.Pos + new Vector2(1.2f, 0);
        Give(world, "wood", 4); Give(world, "wood_hammer", 1);
        world.QueueBatch(bench, "wood_parts", 2);
        SafeTick(world, 6);
        Require(!bench.Processing && bench.Inventory["wood_parts"] == 0, "a bench recipe should wait while its tool is neither slotted nor carried");
        Give(world, "stone_chisel", 1);
        SafeTick(world, Step);
        SafeTick(world, data.Recipes["wood_parts"].Seconds / data.BenchSpeed);
        Require(bench.Inventory["wood_parts"] == 2 && world.Backpack["stone_chisel"] == 1, "the player should work a bench with a carried chisel, twice as fast as crafting by hand");
        Require(!world.SlotTool(bench, "wood_hammer") || world.BenchTool(bench, "chisel") == null, "a hammer must not fill the chisel slot");
        Require(world.SlotTool(bench, "stone_chisel"), "the chisel should go into its slot");
        Require(world.Backpack["stone_chisel"] == 0, "the chisel should leave the backpack");
        Require(!world.SlotTool(bench, "stone_chisel"), "a second chisel should not fit the one slot");
        SafeTick(world, data.Recipes["wood_parts"].Seconds / data.BenchSpeed + Step);
        Require(bench.Inventory["wood_parts"] == 4, "a bench should work with its slotted chisel");
        var worker = AddWorker(world, bench.Pos + Vector2.One);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, new Vector2(14, 10)));
        chest.Inventory.Add("wood", 2);
        world.UnslotTool(bench, "stone_chisel");
        world.SetRecipe(bench, "wood_parts");
        world.Assign(worker, bench);
        world.Player = new Vector2(30, 30);
        SafeTick(world, 12);
        Require(worker.Status.Contains("chisel") && world.Backpack["stone_chisel"] == 1 && bench.Inventory["wood_parts"] + chest.Inventory["wood_parts"] == 4, "a bench worker should wait for a slotted tool and say which one the bench is missing");
        bench.Tools!.Add("stone_chisel", 1);
        SafeTick(world, 40, until: () => chest.Inventory["wood_parts"] >= 8 && chest.Inventory["wood"] == 0);
        Require(chest.Inventory["wood_parts"] >= 8 && chest.Inventory["wood"] == 0, "a bench worker should fetch wood, work the bench and store the Wood parts");

        world = EmptyWorld(data);
        bench = world.Add(ThingKind.Bench, new Vector2(10, 10));
        world.Player = bench.Pos + new Vector2(1.2f, 0);
        Give(world, "wood", 12); Give(world, "wood_hammer", 1); Give(world, "steel_hammer", 1);
        Require(world.SlotTool(bench, "wood_hammer"), "the mallet should go into the hammer slot");
        world.QueueBatch(bench, "crate", 2);
        Require(world.ToolInUse(bench, "hammer", 0) == "steel_hammer", "the player should work with the carried steel hammer over the slotted mallet");
        // A crate has a base time of 10 s: 5 s at the bench with the mallet, 2.8 s with the steel hammer.
        SafeTick(world, 3.5f);
        Require(bench.Inventory["crate"] == 1, "a bench should work at the speed of a carried steel hammer when only a mallet is slotted");
    }

    private static void CheckRecipeMapHangsItemsUnderWhatTheyAreMadeOutOf(GameData data) {
        Require(data.MadeFrom("wood") == null && data.MadeFrom("coal") == null, "gathered resources should start a chain");
        Require(data.MadeFrom("rake") == "steel_parts" && data.MadeFrom("meat_stew") == "raw_meat" && data.MadeFrom("steel_bar") == "iron_bar", "a product should hang under its first input");
        Require(data.MadeFrom(Water.Liquid) == Water.Empty && data.MadeFrom("wheat") == "wheat_seeds" && data.MadeFrom("fertilizer") == "leaves", "what no recipe makes should hang under what it comes out of");
        Require(data.MadeOutOf("steel_parts").Order().SequenceEqual(new[] { "rake", "steel_axe", "steel_chisel", "steel_hammer", "steel_pick", "steel_shovel" }), "steel parts should lead to the six steel tools");
        Require(data.MadeOutOf("wood").SequenceEqual(new[] { "wood_parts", "torch", "charcoal", "crate" }), "the longest chains out of an item should come first");
        Require(data.RecipeOf("crate")?.Group == RecipeGroup.Containers && data.RecipeOf("stone_chisel")?.Group == RecipeGroup.Tools && data.RecipeOf("wood_parts")?.Group == RecipeGroup.Materials && data.RecipeOf("bread")?.Group == RecipeGroup.Food, "recipes should be grouped by what they make");
    }

    /// <summary>Tin ore is smelted like iron: the stone furnace turns 2 tin ore into a tin bar.</summary>
    private static void CheckStoneFurnaceSmeltsTinOreIntoBars(GameData data) {
        var world = EmptyWorld(data);
        Give(world, "tin_ore", 4);
        var furnace = world.Add(ThingKind.Furnace, Site(3, 0));
        world.Player = furnace.Pos + new Vector2(1.2f, 0);
        Give(world, "coal", 2);
        world.SetRecipe(furnace, "tin_bar");
        world.LoadBatch(furnace, 2);
        SafeTick(world, data.Recipes["tin_bar"].Seconds * 2 + 1, until: () => furnace.Inventory["tin_bar"] >= 2);
        world.Collect(furnace);
        Require(world.Backpack["tin_bar"] == 2 && world.Backpack["tin_ore"] == 0, "the stone furnace should smelt 2 tin ore into a tin bar");
    }

    private static void CheckTinCansNeedASteelHammer(GameData data) {
        var world = EmptyWorld(data);
        Give(world, "tin_sheet", 2);
        var bench = BenchLeftWithAMallet(world, "tin_can");
        Require(!bench.Processing, "tin cans should wait while only a wooden mallet is slotted");
        Require(bench.Inventory["tin_can"] == 0, "tin cans should not be made with a wooden mallet");
        Require(world.BenchTool(bench, "hammer", 2) == null,
            "a wooden mallet should not count as a hammer for tin cans");
        SwapMalletForSteelHammer(world, bench);
        SafeTick(world, data.Recipes["tin_can"].Seconds / data.BenchSpeed / data.Items["steel_hammer"].Speed + 1, until: () => bench.Inventory["tin_can"] >= 2);
        Require(bench.Inventory["tin_can"] == 2, "a steel hammer should turn one tin sheet into two cans");
    }

    private static void CheckSteelChiselCarvesAMortarAndWorksTwiceAsFast(GameData data) {
        var world = EmptyWorld(data);
        Give(world, "stone", 3); Give(world, "stone_chisel", 1);
        Require(world.CraftBlock("mortar") == "Needs a steel chisel in your backpack.", "a stone chisel should not carve a mortar");
        Give(world, "steel_chisel", 1);
        Require(world.BestTool("chisel") == "steel_chisel" && world.Craft("mortar"), "a steel chisel should carve a mortar from stone by hand");
        SafeTick(world, data.Recipes["mortar"].Seconds / 2 + .25f);
        Require(world.Backpack["mortar"] == 1, "a steel chisel should work twice as fast");
        Give(world, "wood", 1);
        Require(world.Craft("wood_parts"), "a steel chisel should do everything a stone chisel does");
        SafeTick(world, data.Recipes["wood_parts"].Seconds / 2 + .25f);
        Require(world.Backpack["wood_parts"] == 2, "Wood parts should come twice as fast with a steel chisel");
    }

    /// <summary>
    /// The cooking table's mortar recipes only advance while someone works the slotted mortar, its fire recipes cook unattended on their fuel, and dough needs no fire.
    /// The canning station seals food into tin cans over its fire.
    /// </summary>
    private static void CheckCookingTableCrushesBerriesAndCooksJam(GameData data) {
        var world = EmptyWorld(data);
        var table = world.Add(ThingKind.Cooktable, new Vector2(20, 20));
        world.Player = table.Pos + new Vector2(1, 0);
        Give(world, "mortar", 1); Give(world, "stone_chisel", 1); Give(world, "berries", 20);
        Require(!world.SlotTool(table, "stone_chisel"), "the cooking table should refuse a chisel");
        Require(world.SlotTool(table, "mortar"), "the cooking table should slot a mortar");
        Require(world.BenchTool(table, "mortar") == "mortar",
            "the cooking table's slotted mortar should count as its tool");
        world.SetRecipe(table, "crushed_berries");
        Require(!world.BatchCost(table).ContainsKey("wood"), "crushing berries should burn no fuel");
        world.LoadBatch(table, 2);
        world.Player = new Vector2(40, 40);
        SafeTick(world, 30);
        Require(table.Inventory["crushed_berries"] == 0, "the mortar should not work without someone at it");
        var cook = AddWorker(world, table.Pos + new Vector2(0, 1));
        world.Assign(cook, table);
        SafeTick(world, 25, until: () => table.Inventory["crushed_berries"] >= 2);
        Require(table.Inventory["crushed_berries"] == 2 && table.Inventory["berries"] == 0,
            "a worker should crush ten berries into one serving per batch");
        world.Assign(cook, null);

        world.Player = table.Pos + new Vector2(1, 0);
        world.Collect(table);
        world.SetRecipe(table, "berry_jam");
        Give(world, "coal", 1);
        world.LoadBatch(table);
        Require(world.BatchCost(table).SequenceEqual(new Dictionary<string, int> { ["crushed_berries"] = 2 }) && world.FuelOf(table) == "coal", "jam should take crushed berries and burn the coal it is loaded with");
        world.Player = new Vector2(40, 40);
        SafeTick(world, data.Recipes["berry_jam"].Seconds + 1, until: () => table.Inventory["berry_jam"] > 0);
        Require(table.Inventory["berry_jam"] == 1 && table.Burner!["coal"] == 0, "jam should cook on its own over the fire");
        world.Player = table.Pos + new Vector2(1, 0);
        world.Collect(table);
        Require(table.Inventory[BerryJam.Liquid] == 1 && world.Backpack[BerryJam.Liquid] == 0, "loose jam must stay at the table without a vessel");
        Give(world, Water.Empty);
        world.Collect(table);
        Require(table.Inventory[BerryJam.Liquid] == 0 && Vessels.Count(world.Backpack, Water.Empty, BerryJam.Liquid, 1) == 1, "an empty bottle should take one liter of jam");

        var cannery = world.Add(ThingKind.Cannery, new Vector2(24, 20));
        world.Player = cannery.Pos + Vector2.One;
        world.SetRecipe(cannery, "canned_jam");
        Give(world, "tin_can"); Give(world, "wood", 2);
        world.LoadBatch(cannery);
        Require(cannery.Inventory[BerryJam.Liquid] == 1 && world.Backpack[Water.Empty] == 1, "loading a batch should pour one liter of jam and keep the bottle");
        SafeTick(world, data.Recipes["canned_jam"].Seconds + 1, until: () => cannery.Inventory["canned_jam"] > 0);
        Require(cannery.Inventory["canned_jam"] == 1 && cannery.Inventory.Count == 1, "the cannery should turn jam and one tin can into canned jam");

        world.Player = table.Pos + Vector2.One;
        world.SetRecipe(table, "dough");
        Require(world.BatchCost(table).Keys.Order().SequenceEqual(new[] { "flour", Water.Liquid }), "dough should need no fire");
    }

    private static void CheckCanneryAndFurnaceTakeTheirFoodRecipes(GameData data) {
        var world = EmptyWorld(data);
        world.Player = new Vector2(40, 40);
        var cannery = world.Add(ThingKind.Cannery, new Vector2(24, 20));
        world.SetRecipe(cannery, "canned_meat_stew");
        cannery.Inventory.Add("meat_stew", 1); cannery.Inventory.Add("tin_can", 1); cannery.Burner!.Add("wood", 2);
        SafeTick(world, data.Recipes["canned_meat_stew"].Seconds + 1, step: 1f / 60, until: () => cannery.Inventory["canned_meat_stew"] > 0);
        Require(cannery.Inventory["canned_meat_stew"] == 1, "the canning station should seal stew into a can");
        Require(cannery.Inventory.Count == 1, "the canning station should use up its ingredients");
        Require(cannery.Burner.Count == 0, "the canning station should burn its wood");

        var furnace = world.Add(ThingKind.Furnace, new Vector2(28, 20));
        world.SetRecipe(furnace, "bread");
        Require(world.BatchCost(furnace).Keys.SequenceEqual(new[] { "dough" }) && world.FuelBlock(furnace, "wood") == null, "bread should bake from dough over the furnace's fire");
    }

    /// <summary>By hand, the mortar is carried like any other tool.</summary>
    private static void CheckCookingTableGrindsWithACarriedMortar(GameData data) {
        var world = EmptyWorld(data);
        var table = world.Add(ThingKind.Cooktable, new Vector2(20, 20));
        world.Player = table.Pos + new Vector2(1, 0);
        Give(world, "mortar", 1); Give(world, "berries", 10);
        world.QueueBatch(table, "crushed_berries");
        SafeTick(world, data.Recipes["crushed_berries"].Seconds + 1, until: () => table.Inventory["crushed_berries"] > 0);
        Require(table.Inventory["crushed_berries"] == 1 && world.Backpack["mortar"] == 1, "the player should crush berries at the table with the mortar they carry");
    }

    private static void CheckCrushingBerriesByHandNeedsACarriedMortar(GameData data) {
        var world = EmptyWorld(data);
        Give(world, "mortar", 1); Give(world, "berries", 10);
        Require(world.CraftBlock("crushed_berries") == null, "berries should be crushed by hand with a carried mortar");
        Drop(world, "mortar", 1);
        Require(world.CraftBlock("crushed_berries") != null, "crushing berries by hand should need the mortar");
    }

    /// <summary>
    /// From a player's save: a packer stood on the far side of their packing station, close enough to the packing spot to count as there for the path search,
    /// with the station between them; they stood still with "Path blocked".
    /// </summary>
    private static void CheckAWorkerBesideAStationWalksRoundItToWorkIt(GameData data) {
        var world = EmptyWorld(data);
        var packer = world.Add(ThingKind.Packer, Terrain.Spawn + new Vector2(6, 6));
        world.SetPacking(packer, "berries");
        packer.Inventory.Add("berries", 12); packer.Inventory.Add("crate", 2);
        var worker = Staff(world, packer, JobKind.Produce);
        worker.Pos = packer.Pos + new Vector2(-.49f, .5f);
        Work(world, 10, () => worker.WorkState == WorkerWorkState.Hammering);
        Require(worker.WorkState == WorkerWorkState.Hammering, $"a packer beside the far side of the station should walk round it and pack, not \"{worker.Status}\"");
    }

    /// <summary>A chest stands on the spot a pumper works the bellows from; they pump from as near to it as they get, rather than walking to and fro.</summary>
    private static void CheckAWorkerWhoseWorkSpotIsBlockedWorksFromAsNearAsTheyGet(GameData data) {
        var world = EmptyWorld(data);
        var forge = world.Add(ThingKind.Reinforced, Terrain.Spawn + new Vector2(6, 6));
        forge.Inventory.Add("iron_bar", 20); forge.Inventory.Add("coal", 20); forge.Burner!.Add("coal", 10);
        TakeEverything(world, world.Add(ThingKind.Chest, forge.Pos + World.BellowsStand));
        var pumper = Staff(world, forge, JobKind.Bellows);
        Work(world, 10, () => pumper.WorkState == WorkerWorkState.Pumping);
        Require(pumper.WorkState == WorkerWorkState.Pumping, $"a pumper whose spot a chest stands on should pump from beside it, not \"{pumper.Status}\"");
    }

    private static void CheckOnlyFirstFurnaceWorkerPumpsBellows(GameData data) {
        var world = EmptyWorld(data);
        var furnace = world.Add(ThingKind.Reinforced, new Vector2(20, 20));
        // Bellows are pumped only while there is something to smelt.
        furnace.Inventory.Add("iron_bar", 20); furnace.Inventory.Add("coal", 20); furnace.Burner!.Add("coal", 10);
        var bellowsWorker = AddWorker(world, furnace.Pos + World.BellowsStand);
        var secondWorker = AddWorker(world, furnace.Pos);
        world.Assign(bellowsWorker, furnace);
        world.Assign(secondWorker, furnace);

        world.Tick(.25f);
        Require(bellowsWorker.WorkState == WorkerWorkState.Pumping,
                "the assigned furnace bellows operator should enter pumping state through World.Tick");

        // Only the bellows operator pumps: extra crew with nothing to fetch never joins.
        var thirdWorker = AddWorker(world, furnace.Pos);
        world.Assign(thirdWorker, furnace);
        for (int i = 0; i < 40; i++) {
            world.Tick(.25f);
            Require(world.Workers.Count(w => w.WorkState == WorkerWorkState.Pumping) <= 1,
                    "at most one worker should pump the bellows at a time");
        }
        Require(bellowsWorker.WorkState == WorkerWorkState.Pumping && bellowsWorker.Assignment == furnace.Id && furnace.Heat > 0,
                "the first assigned worker should keep operating the bellows with extra crew assigned, heating the furnace");
    }

    /// <summary>A packing station packs only while worked, one item at a time, names the crate after its good, and holds a full crate until it is carried out.</summary>
    private static void CheckPackingStationTakesOnlyItsGoodAndPacksCrates(GameData data) {
        var world = EmptyWorld(data);
        var packer = world.Add(ThingKind.Packer, new Vector2(20, 20));
        world.Player = packer.Pos + new Vector2(1, 0);
        world.SetPacking(packer, "bread");
        Require(packer.Packs == "bread", "a packing station should be set to pack bread");
        Require(world.Holds(packer, "bread"), "a packing station should take its own good");
        Require(world.Holds(packer, "crate"), "a packing station should take empty crates");
        Require(!world.Holds(packer, "berries"), "a packing station should refuse another good");
        packer.Inventory.Add("bread", 13); packer.Inventory.Add("crate", 2);
        world.Player = new Vector2(40, 40);
        SafeTick(world, 10);
        Require(packer.Output!.Count == 0 && packer.Inventory["bread"] == 13, "a packing station should not pack while nobody works it");
        world.Player = packer.Pos + new Vector2(1, 0);
        SafeTick(world, data.PackSeconds * data.CrateCapacity + 1, until: () => packer.Output.First() is string packed && world.Packed(packed)?["bread"] >= data.CrateCapacity);
        string crate = packer.Output.First()!;
        Require(world.FilterEntryOf(crate) == World.CrateOf("bread"), $"the player working it should pack a crate of its good: {crate}");
        Require(world.Packed(crate)!["bread"] == data.CrateCapacity, $"the player working it should pack a crate of twelve bread: {crate}");
        Require(packer.Inventory["bread"] == 1, $"the packing station should use up one bread: {crate}");
        Require(packer.Inventory["crate"] == 1, $"the packing station should use up one empty crate: {crate}");
        SafeTick(world, 10);
        Require(packer.Output.Count == 1 && packer.Inventory["bread"] == 1, "a full crate should wait in the output and stop packing until it is carried out");
    }

    /// <summary>
    /// A settlement by the lake, run only by workers, sells each end product by cart within a few days.
    /// Workers mine, chop, rake, pick and fetch water; they smelt, forge, hammer, grind, bake, cook and can; and they make crates, pack them and stock the post.
    /// </summary>
    /// <summary>With no storage taking pickaxes, the bench keeps its finished pickaxes and its worker goes on making more.</summary>
    private static void CheckBenchKeepsMakingToolsWithNowhereElseToPutThem(GameData data) {
        var world = EmptyWorld(data);
        var bench = world.Add(ThingKind.Bench, new Vector2(20, 20));
        world.SetRecipe(bench, "steel_pick");
        bench.Tools!.Add("steel_hammer", 1);
        // Piles take only the one resource they hold, so nothing takes a pickaxe.
        world.Add(ThingKind.Pile, bench.Pos + new Vector2(4, 0)).Inventory.Add("steel_parts", 20);
        world.Add(ThingKind.Pile, bench.Pos + new Vector2(8, 0)).Inventory.Add("wood_parts", 10);
        var worker = AddWorker(world, bench.Pos + new Vector2(0, 1));
        worker.Wage = 18;
        world.SetDuty(worker, bench, JobKind.Produce, true); world.SetDuty(worker, bench, JobKind.Haul, true);
        Work(world, 180, () => bench.Inventory["steel_pick"] >= 3);
        Require(bench.Inventory["steel_pick"] >= 3, $"the bench should keep making pickaxes it has nowhere else to put: {bench.Inventory["steel_pick"]} made");
    }

    private static void CheckCrewKeepsForgeHot(GameData data) {
        var world = EmptyWorld(data);
        var furnace = world.Add(ThingKind.Reinforced, new Vector2(20, 20));
        furnace.Heat = World.SteelHeat + 5;
        // Bellows are pumped only while there is something to smelt.
        furnace.Inventory.Add("iron_bar", 20); furnace.Inventory.Add("coal", 20); furnace.Burner!.Add("coal", 10);
        // The worker starts far off, so the forge would cool past the bar before they arrive to pump.
        world.Assign(AddWorker(world, new Vector2(30, 30)), furnace);
        SafeTick(world, 4);
        Require(furnace.Heat >= World.SteelHeat, "a working crew should keep the forge at or above the clear bar");
        var crew = world.Workers[0];
        crew.WageDebt = crew.Wage;
        SafeTick(world, 5);
        Require(furnace.Heat < World.SteelHeat, "a striking crew should let the forge cool below the clear bar");
        foreach (var w in world.Workers.ToList()) world.Fire(w);
        SafeTick(world, 5);
        Require(furnace.Heat < World.SteelHeat, "without a crew the forge should cool below the clear bar");
    }

    /// <summary>
    /// A new settlement sees on the map every building the build menu lists and everything the crafting menu makes by
    /// hand, each with what it is made of followed down to ingredients, fuels and tools.
    /// </summary>
    private static void CheckEveryBuildingAndHandRecipeShowsOnTheRecipeMapFromTheStart(GameData data) {
        var world = EmptyWorld(data);
        foreach (string building in new[] { "bench", "furnace", "reinforced", "anvil", "cooktable", "cannery", "pump", "steel_piping", "insulated_pipe" })
            Require(world.MapDiscovery.Of(building) == MapState.NotMade, $"the {building} should show on the map before anyone builds it");
        foreach (string material in new[] { "cotton_seeds", "cotton", "cloth", "nettle", "nettle_rope", "pipe_insulation" })
            Require(world.MapDiscovery.Of(material) == MapState.NotMade, $"the Insulated pipe plan should reveal {material} before the first bench is built");
        Require(world.MapDiscovery.Of("steel_pipe") == MapState.NotMade, "the steel pipe that steel piping costs should show on the map");
        Require(world.MapDiscovery.Of("iron_ore") == MapState.NotMade, "the iron ore that steel bars are made from should show on the map");
        Require(world.MapDiscovery.Of("charcoal") == MapState.NotMade, "charcoal, a fuel for smelting iron, should show on the map");
        Require(world.MapDiscovery.Of("torch") == MapState.NotMade, "a torch, which is made by hand, should show on the map");
        Require(world.MapDiscovery.Of("canned_jam") == MapState.Undiscovered, "canned jam, made only at a canning station nobody built, should stay undiscovered");
        Achieve(world, "furnace");
        Require(world.MapDiscovery.Of("furnace") == MapState.Made, "a building once built should show as built");
    }

    /// <summary>A built station shows on the map everything it makes, with what that is made of.</summary>
    private static void CheckABuiltStationShowsWhatItMakesOnTheRecipeMap(GameData data) {
        var world = EmptyWorld(data);
        string[] benchWork = ["steel_shovel", "rake", "lantern", "bug_net", FishingRod.NettleFishLine];
        foreach (string item in benchWork)
            Require(world.MapDiscovery.Of(item) == MapState.Undiscovered, $"the {item} should stay undiscovered before a crafting bench is built");
        Achieve(world, "bench");
        foreach (string item in benchWork)
            Require(world.MapDiscovery.Of(item) == MapState.NotMade, $"a built crafting bench should show the {item} it makes on the map");
        Require(world.MapDiscovery.Of("nettle") == MapState.NotMade, "the nettle that rope is twisted from should show with it");
        Require(world.MapDiscovery.Of("canned_jam") == MapState.Undiscovered, "a built crafting bench should leave canned jam undiscovered");
        Achieve(world, "cannery");
        Require(world.MapDiscovery.Of("canned_jam") == MapState.NotMade, "a built canning station should show the canned jam it makes");
    }

    /// <summary>What a player holds shows on the map, and the resources the settlement has seen show once the map opens.</summary>
    private static void CheckHeldItemsAndSeenResourcesShowOnTheRecipeMap(GameData data) {
        var world = EmptyWorld(data);
        Require(world.MapDiscovery.Of("canned_meat_stew") == MapState.Undiscovered, "canned stew nobody holds should stay undiscovered");
        Give(world, "canned_meat_stew", 1);
        Require(world.MapDiscovery.Of("canned_meat_stew") == MapState.NotMade, "canned stew in the player's backpack should show on the map");

        string[] resources = ["acorn", Firebugs.Item, Beach.Sand];
        foreach (string item in resources)
            Require(world.MapDiscovery.Of(item) == MapState.Undiscovered, $"{item} nobody has seen should stay undiscovered");
        world.Add(ThingKind.Acorn, world.Player + Vector2.Right * 2, 1);
        world.Add(ThingKind.Firebug, world.Player + Vector2.Left * 2, 1);
        world.Look();
        Require(world.MapDiscovery.Of("acorn") == MapState.Undiscovered, "an acorn seen while the map is open should wait for the map to open again");
        world.MapDiscovery.ReadSeen();
        Require(world.MapDiscovery.Of("acorn") == MapState.NotMade, "an acorn the player has seen should show on the map");
        Require(world.MapDiscovery.Of(Firebugs.Item) == MapState.NotMade, "a firebug in the player's sight should show on the map");
        world.Player = Enumerable.Range(0, Terrain.Size * Terrain.Size).Select(i => new Vector2(i % Terrain.Size, i / Terrain.Size)).First(Beach.IsSand);
        world.Look();
        world.MapDiscovery.ReadSeen();
        Require(world.MapDiscovery.Of(Beach.Sand) == MapState.NotMade, "beach sand the player has seen should show on the map");
    }
}
