using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static ModelSteps;
using static PlayerSteps;
using static SetupSteps;
using static WorldSteps;
using static WorkerSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>The UI checks of crafting: the crafting menu and the recipe map, a station's recipe boards, slots and marks, and the player working a station.</summary>
    private async Task RunCraftingUIChecks() {
        await TestClean(CheckHarvestingBesideAStationStopsHammering);
        await TestClean(CheckIdlePlayerBesideACookingTableGrindsWithItsMortar);
        await TestClean(CheckIdlePlayerBesideABenchKnocksWithItsHammer);
        await TestClean(CheckStrikerBesideAStationLeavesThePlayerHammering);
        await TestClean(CheckPlayerCanCancelOnlyTheCurrentStationBatch);
        await TestClean(CheckAnvilWithoutAHammerLeavesThePlayerIdle);
        await TestClean(CheckIdlePlayerAtAnAnvilSwingsItsSlottedSteelHammerOffTheStand);
        await TestClean(CheckSmithSwingsTheAnvilsSlottedHammerOffTheStand);
        await TestClean(CheckEveryHammerBlowLandsOnTheStationsWorkTop);
        await TestClean(CheckPackingStationListsGoodsAndTakesBackpackClicks);
        await TestClean(CheckCraftingMenuMakesChiselAndTorchByHand);
        await TestClean(CheckBenchLoadsInputsByHandAndWithCraft);
        await TestClean(CheckOutputSlotTakesBackOnlyWhatTheRecipeMakes);
        await TestClean(CheckStationRecipeCardChangesSelectionAndShowsDetails);
        await TestClean(CheckStationCraftButtonShowsItsQueueAndTakesModifiers);
        await TestClean(CheckHandCraftButtonQueuesAndReturnsWaitingBatches);
        await TestClean(CheckClickingARecipeLeavesWorkerProductionInPlace);
        await TestClean(CheckStationShakesWhileBusyThenTurnsToAnotherRecipe);
        await TestClean(CheckHoldingTheXDoesNotCancelTheNextBatch);
        await TestClean(CheckTheXHidesOnceTheBatchIsMade);
        await TestClean(CheckStationInputLeftoversBlockRecipeSelection);
        await TestClean(CheckStationFuelCanBeRemovedAfterTheWorkerRecipeChanges);
        await TestClean(CheckTheFuelBarRunsDownForOneCoalAndResetsWithTheNext);
        await TestClean(CheckWorkerWindowSetsWhatTheStationProduces);
        await TestClean(CheckCraftButtonWalksToTheWorkSpotOfAWorkedStationOnly);
        await RunRecipeCardUIChecks();
        await RunRecipeReadyChecks();
        await TestClean(CheckRecipeGroupsCloseAndOpenOnAClick);
        await TestClean(CheckBenchShowsItsToolsBesideThePageAndWhereARecipesToolIs);
        await TestClean(CheckRecipeListKeepsItsPlaceWhenThePageDrawsAgain);
        await TestClean(CheckCraftingLeavesTheRecipeMapOnTheBottomBar);
        await TestClean(CheckRecipeMapOpensFromTheBottomBarAndShowsEveryItemOnce);
        await TestClean(CheckAltClickFilterItemsLooksThemUpWithoutEditingFilters);
        await TestClean(CheckMarkedMineIsDiscoveredWithoutBeingBuilt);
        await TestClean(CheckRecipeMapDetailsAreStackedOnTheRight);
        await TestClean(CheckRecipeMapGroupsCoalAndWheatWithTheirChains);
        await TestClean(CheckRecipeMapShowsHowToFillALantern);
        await TestClean(CheckUndiscoveredMapItemsStayAnonymous);
        await TestClean(CheckDiscoveryRevealsAProductInTheOpenItemTree);
        await TestClean(CheckBuildingsBranchFromTheirMainMaterialAndShowRecipes);
        await TestClean(CheckItemTreeShowsDirectActions);
        await TestClean(CheckItemTreeGroupsMiningAndMineConstruction);
        await TestClean(CheckItemTreeShowsContainerUsesWithoutHandling);
        await TestClean(CheckLiquidItemTreesShowDirectUses);
        await TestClean(CheckSingleResultItemTreeUsesAStraightLine);
        await TestClean(CheckBottleFillsShareOneRecipeMapEntry);
        await TestClean(CheckAltClickBackpackItemOpensItsRecipeMapEntry);
        await TestClean(CheckAltClickHotbarItemOpensItsRecipeMapEntry);
        await TestClean(CheckAltClickRecipeShowsTheProductWithoutQueueing);
        await TestClean(CheckAltClickIngredientInTheActiveCraftingRow);
        await TestClean(CheckAltClickTheFuelShownInAnEmptyBurner);
        await TestClean(CheckAltClickTheToolShownInAnEmptyToolSlot);
        await TestClean(CheckRecipeMapChipsLightTheirItemAndShowLeadsToTheStation);
        await TestClean(CheckGameGoesOnUnderTheOpenRecipeMap);
        await TestClean(CheckItemTreeFollowsOneDirectRecipeAtATime);
        await TestClean(CheckItemTreeBranchesToEachRecipeProduct);
        await TestClean(CheckItemTreeBackRestoresTheMainMap);
        await TestClean(CheckItemTreeOpensFromADetailThumbnail);
        await TestClean(CheckItemTreeDistinguishesIngredientsFuelAndFixedTools);
        await TestClean(CheckNewAnvilMakesSteelPartsAndLoadsFromTheBackpack);
    }

    /// <summary>A player harvesting beside a running station is busy with the harvest, so their figure stops hammering.</summary>
    private async Task CheckHarvestingBesideAStationStopsHammering() {
        var start = world.Player;
        var farm = Hosted.Add(ThingKind.Farm, start + new Vector2(-3, 3)); farm.FarmStage = FarmStage.Ripe;
        await WarpAndWait(farm.Pos + new Vector2(.9f, -.9f));
        var anvil = Hosted.Add(ThingKind.Anvil, world.Player + new Vector2(-.5f, -1.2f)); SlotPlainestTools(Hosted, anvil);
        Give(Hosted, "steel_bar", 1); Hosted.QueueBatch(anvil, "steel_parts");
        await Until(() => view.PlayerAnimation == ActorAction.Hammer, "the idle player hammering at the anvil beside it", 3);
        var point = RightPress(farm.Pos);
        await Until(() => farm.Progress > 0 && view.Gathering, "holding RMB on a ripe farm plot beside the anvil harvesting by hand", 3);
        Require(anvil.Processing && world.Near(anvil) && view.PlayerAnimation != ActorAction.Hammer, "A player harvesting beside a running anvil must not be shown hammering.");
        await ReleaseGather(point);
        RemoveThings(Hosted, t => t == farm || t == anvil); await WarpAndWait(start);
    }

    /// <summary>A player standing idle beside a cooking table that is crushing berries grinds with its mortar, which leaves the counter for their hands.</summary>
    private async Task CheckIdlePlayerBesideACookingTableGrindsWithItsMortar() {
        // The server's position, since the window's copy may not have caught up with the last check's warp.
        int soundsBefore = sounds.Played;
        var table = Hosted.Add(ThingKind.Cooktable, Hosted.Player + new Vector2(1.2f, 0));
        table.Tools!.Add("mortar", 1); Give(Hosted, "berries", 20); Hosted.QueueBatch(table, "crushed_berries", 2);
        await Until(() => table.Processing && view.PlayerAnimation == ActorAction.Grind && sounds.Heard("grind_mortar", soundsBefore), "the idle player grinding at the cooking table beside it, with the pestle heard", 4);
        Require(view.PropOf(table.Id) is StoveProp { Mortar.Visible: false }, "The mortar must be off the counter while the player grinds with it.");
        RemoveThings(Hosted, t => t == table);
    }

    /// <summary>
    /// A player with no hammer of their own, standing idle beside a bench that is making a crate, hammers it with the
    /// bench's own knock, swinging its slotted hammer off the bench top.
    /// </summary>
    private async Task CheckIdlePlayerBesideABenchKnocksWithItsHammer() {
        // With no hammer of their own, the player swings the bench's.
        int steel = Drop(Hosted, "steel_hammer"), wood = Drop(Hosted, "wood_hammer");
        // The server's position, since the window's copy may not have caught up with the last check's warp.
        int soundsBefore = sounds.Played;
        var bench = Hosted.Add(ThingKind.Bench, Hosted.Player + new Vector2(1.2f, 0));
        bench.Tools!.Add("wood_hammer", 1); Give(Hosted, "wood", 6); Hosted.QueueBatch(bench, "crate");
        await Until(() => bench.Processing && view.PlayerAnimation == ActorAction.Hammer && sounds.Heard("bench_work", soundsBefore), "the idle player hammering at the bench beside it with its knock", 4);
        Require(view.PropOf(bench.Id) is BenchProp { Hammer.Shown: null }, "The bench's slotted hammer must be off its top while the player swings it.");
        RemoveThings(Hosted, t => t == bench);
        if (steel > 0) Give(Hosted, "steel_hammer", steel);
        if (wood > 0) Give(Hosted, "wood_hammer", wood);
    }

    /// <summary>The player beside the anvil takes over a hard-hat batch when the smith goes on strike.</summary>
    private async Task CheckStrikerBesideAStationLeavesThePlayerHammering() {
        var anvil = Hosted.Add(ThingKind.Anvil, Hosted.Player + new Vector2(1.4f, 0)); SlotPlainestTools(Hosted, anvil);
        Hosted.SetRecipe(anvil, "steel_parts");
        Give(Hosted, "steel_bar", 1); Hosted.LoadInput(anvil, "steel_bar", 1);
        var smith = AddWorker(Hosted, anvil.Pos + new Vector2(0, 1.2f)); Hosted.Assign(smith, anvil);
        await Until(() => anvil.Processing && smith.WorkState == WorkerWorkState.Hammering,
            "the smith hammering a hard-hat batch at the anvil", 3);
        Require(view.PlayerAnimation != ActorAction.Hammer, "Only the smith should be shown hammering while at work.");
        smith.WageDebt = 1;
        await Until(() => anvil.Processing && view.PlayerAnimation == ActorAction.Hammer,
            "the player taking over the smith's hard-hat batch", 2);
        smith.WageDebt = 0; Hosted.Fire(smith);
        RemoveThings(Hosted, t => t == anvil);
    }

    /// <summary>The X discards a paused batch at the anvil without spending the next batch's steel or taking the worker mark off.</summary>
    private async Task CheckPlayerCanCancelOnlyTheCurrentStationBatch() {
        // Once the smith has begun, nobody has a hammer for the waiting batch, so it stays waiting when the current one is gone.
        var home = world.Player;
        int hammers = Drop(Hosted, "steel_hammer");
        var anvil = Hosted.Add(ThingKind.Anvil, Hosted.Player + new Vector2(2, 0)); SlotPlainestTools(Hosted, anvil);
        Hosted.SetRecipe(anvil, "steel_parts");
        await ClickOn(anvil);
        Require(Named("cancel_batch")?.IsVisibleInTree() != true, "An idle station must show no X over its progress bar.");
        int carried = Hosted.Backpack["steel_bar"];
        Give(Hosted, "steel_bar", 2); Hosted.LoadInput(anvil, "steel_bar", 1);
        var smith = AddWorker(Hosted, anvil.Pos + new Vector2(0, 1.2f)); Hosted.Assign(smith, anvil);
        await Until(() => anvil.Processing, "the smith starting a hard-hat batch of steel parts", 3);
        Hosted.Fire(smith); anvil.Tools!.Remove("steel_hammer", 1); Hosted.QueueBatch(anvil, "steel_parts");
        await Until(() => Named("cancel_batch")?.IsVisibleInTree() == true, "an X over the current batch", 2);
        var cancel = Named("cancel_batch")!;
        Require(cancel.GetGlobalRect().End.Y <= OnPage("progress")!.GetGlobalRect().Position.Y, "The X must sit above the progress bar.");
        await Click(cancel);
        await Until(() => !anvil.Processing && Named("cancel_batch")?.IsVisibleInTree() != true, "the current batch and its X going away", 2);
        Require(anvil.Batches == 1 && anvil.Keep == "steel_parts" && anvil.Inventory["steel_bar"] == 1,
            "The waiting batch, its steel bar and the worker mark must stay.");
        Require(anvil.Inventory["steel_parts"] == 0 && world.Backpack["steel_bar"] == carried,
            "The cancelled batch must make no product and give back no steel bar.");
        RemoveThings(Hosted, t => t == anvil); await CloseWithEsc();
        if (hammers > 0) Give(Hosted, "steel_hammer", hammers);
        // The open page pulled the player to the anvil.
        Warp(Hosted, home);
        await Until(() => world.Player.DistanceTo(home) < .1f, "returning to the clearing", 2);
    }

    /// <summary>An anvil whose hammer is taken off mid-batch waits for one, so the player beside it with none stops hammering.</summary>
    private async Task CheckAnvilWithoutAHammerLeavesThePlayerIdle() {
        int carried = Drop(Hosted, "steel_hammer");
        var anvil = Hosted.Add(ThingKind.Anvil, world.Player + new Vector2(1.4f, 0)); SlotPlainestTools(Hosted, anvil);
        Give(Hosted, "steel_bar", 2); Hosted.QueueBatch(anvil, "steel_parts", 2);
        await Until(() => anvil.Processing && view.PlayerAnimation == ActorAction.Hammer, "the idle player hammering a batch at the anvil beside it", 3);
        anvil.Tools!.Remove("steel_hammer", 1);
        await Until(() => view.PlayerAnimation != ActorAction.Hammer, "the player stopping once the anvil has no hammer", 2);
        Require(anvil.Processing, "The anvil must still be on its batch, waiting for a hammer.");
        RemoveThings(Hosted, t => t == anvil);
        if (carried > 0) Give(Hosted, "steel_hammer", carried);
    }

    /// <summary>
    /// A player carrying only a wooden mallet, idle beside an anvil with a steel hammer slotted, swings the steel hammer,
    /// which is off the stand while they do and back on it once the batch is done.
    /// </summary>
    private async Task CheckIdlePlayerAtAnAnvilSwingsItsSlottedSteelHammerOffTheStand() {
        int carried = Drop(Hosted, "steel_hammer");
        Give(Hosted, "wood_hammer", 1);
        var anvil = Hosted.Add(ThingKind.Anvil, world.Player + new Vector2(1.4f, 0)); SlotPlainestTools(Hosted, anvil);
        Give(Hosted, "steel_bar", 1); Hosted.QueueBatch(anvil, "steel_parts");
        await Until(() => view.PlayerAnimation == ActorAction.Hammer && view.PlayerRig.ToolShown == "steel_hammer",
            "the idle player swinging the anvil's slotted steel hammer", 3);
        Require(view.PropOf(anvil.Id) is AnvilProp { Hammer.Shown: null }, "The anvil's slotted hammer must be off the stand while the player swings it.");
        await Until(() => !anvil.Processing && view.PropOf(anvil.Id) is AnvilProp { Hammer.Shown: "steel_hammer" }, "the steel hammer back on the stand once the batch is done", 10);
        RemoveThings(Hosted, t => t == anvil); Drop(Hosted, "wood_hammer", 1);
        if (carried > 0) Give(Hosted, "steel_hammer", carried);
    }

    /// <summary>
    /// A smith hammering at an anvil swings its slotted steel hammer, which is off the stand while they do, even with a
    /// wooden mallet of their own in their tool slot.
    /// </summary>
    private async Task CheckSmithSwingsTheAnvilsSlottedHammerOffTheStand() {
        // Out of the player's reach, so only the smith works it.
        var anvil = Hosted.Add(ThingKind.Anvil, world.Player + new Vector2(6, 0)); anvil.Inventory.Add("steel_bar", 4); SlotPlainestTools(Hosted, anvil);
        Hosted.SetRecipe(anvil, "steel_parts");
        var smith = AddWorker(Hosted, anvil.Pos + new Vector2(0, 1.2f)); smith.Tool = "wood_hammer"; Hosted.Assign(smith, anvil);
        await Until(() => smith.WorkState == WorkerWorkState.Hammering && view.WorkerTool(smith.Id) == "steel_hammer" && view.PropOf(anvil.Id) is AnvilProp { Hammer.Shown: null },
            "the smith hammering with the anvil's slotted steel hammer, not their mallet, and it off the stand", 3);
        // Let go, the smith leaves their mallet in a box where they stood.
        Hosted.Fire(smith);
        RemoveThings(Hosted, t => t == anvil || t.Kind == ThingKind.Grave && t.Pos.DistanceTo(anvil.Pos) < 3);
    }

    /// <summary>A new packing station opens its list of goods; picking one sets what it packs, Shift on a backpack stack loads it, and the idle player beside it packs.</summary>
    private async Task CheckPackingStationListsGoodsAndTakesBackpackClicks() {
        await CloseWithEsc();
        var packer = Hosted.Add(ThingKind.Packer, world.Player + new Vector2(1.6f, 0));
        Give(Hosted, "berries", 5);
        await Click(view.Screen(packer.Pos, .8f));
        Require(Shows(packer) && Named("pack_berries") != null, "A packing station with nothing chosen must open its list of goods.");
        await Click("pack_berries");
        Require(packer.Packs == "berries", "Picking berries must set what the station packs.");
        Require(Named("pack_berries") == null, "Picked berries must leave the list of goods to pack.");
        Require(Named("packed_crate") != null, "The station must show the crate being packed.");
        await ShowBackpack();
        await Holding(Key.Shift, () => Click(BagCellOf("berries")));
        await Until(() => packer.Inventory["berries"] > 0, "Shift on berries in the backpack loading them into the packing station", 2);
        int soundsBefore = sounds.Played;
        packer.Inventory.Add("crate", 1);
        await Until(() => view.PlayerAnimation == ActorAction.Pack && sounds.Heard("rustle", soundsBefore), "the idle player packing at the station beside it, rustling through the goods", 4);
        RemoveThings(Hosted, t => t == packer); Drop(Hosted, "berries"); await CloseWithEsc();
    }

    /// <summary>The torch's popup names the chisel it lacks, the crafting menu makes the chisel from stone by hand and then the torch from wood.</summary>
    private async Task CheckCraftingMenuMakesChiselAndTorchByHand() {
        await CloseWithEsc(); Drop(Hosted, "stone_chisel"); Give(Hosted, "stone", 2); Give(Hosted, "wood", 3);
        await KeyStroke(Key.C);
        Require(ShownPage() == "Crafting", "C must open the crafting menu.");
        // The page rebuilds when the queue moves on, so the card's popup is built afresh.
        var card = (ItemSlot)Named("craft_torch")!;
        var tooltip = card.Popup!();
        AddChild(tooltip);
        try {
            Require(tooltip.FindChild("tooltip_title", true, false) is Label { Text: "Torch" }
                && HasLabel(tooltip, "3 Wood") && HasLabel(tooltip, "10 s"),
                "the shared recipe tooltip must retain the ingredients and time");
            Require(HasMouseShortcut(tooltip, "Recipe map", "Alt +") && !HasLabel(tooltip, "Undo 1")
                && !HasLabel(tooltip, "Shift = X5") && !HasLabel(tooltip, "Ctrl = X10"),
                "the card should still show how to open the Recipe map, with the crafting shortcuts on the Craft button");
            Require(card.GetTooltip().Contains("Tool: Stone chisel, not available")
                && card.GetTooltip().EndsWith("\nAlt-click: Recipe map", StringComparison.Ordinal)
                && !card.GetTooltip().Contains("Right click: Undo 1"),
                "the fallback should name the missing tool and show the Recipe map shortcut");
        } finally { tooltip.QueueFree(); }
        Require(PopupLabel("torch", "tool_state") == "not available", "A torch's popup must say its chisel is not available.");
        Require(PopupLabel("torch", "tool_hint") == "Make one by hand: 2 Stone", "The torch's popup must say how to come by the chisel it lacks.");
        await Click("craft_stone_chisel");
        Require(panel.Details.Visible && world.Crafting.Count == 0 && world.Making == "" && world.Backpack["stone"] == 2,
            "Selecting a recipe must open its details and leave its materials in the backpack.");
        await Click("craft_button");
        await Until(() => World.Waiting(world.Crafting, "stone_chisel") + (world.Making == "stone_chisel" ? 1 : 0) == 1 && world.Backpack["stone"] == 0,
            "the Craft button asking for one chisel and taking its stone", 2);
        // Hand crafting only goes on once the player has stood still a moment.
        Hosted.Tick(World.CraftSettle); Hosted.Tick(world.Data.Recipes["stone_chisel"].Seconds);
        await Until(() => world.Backpack["stone_chisel"] == 1 && PopupLabel("torch", "tool_state") == "available", "the chisel arriving and the torch's popup showing it available", 2);
        int wood = world.Backpack["wood"];
        await Click("craft_torch");
        await Click("craft_button");
        Hosted.Tick(World.CraftSettle); Hosted.Tick(world.Data.Recipes["torch"].Seconds);
        await Until(() => world.Backpack["torch"] == 1, "the finished torch reaching the backpack", 2);
        Require(world.Backpack["torch"] == 1 && world.Backpack["wood"] == wood - 3, "A torch must be made by hand from 3 wood.");
        await CloseWithEsc(); Drop(Hosted, "torch");
    }

    /// <summary>At a bench, one held unit put on an input slot loads one, the Craft button loads a batch and a right click picks up half back.</summary>
    private async Task CheckBenchLoadsInputsByHandAndWithCraft() {
        await CloseWithEsc();
        int wood = Hosted.Backpack["wood"];
        var workbench = Hosted.Add(ThingKind.Bench, world.Player + new Vector2(-1, 0)); Hosted.SetRecipe(workbench, "crate"); Give(Hosted, "wood", 7);
        await ClickOn(workbench); await ShowBackpack();
        await PickUp(BagCell(c => CellShowsItem(c, "wood")));
        await RightClick("input_wood");
        await Until(() => workbench.Inventory["wood"] == 1, "a right click with Wood held putting one in the input slot", 2);
        await KeyStroke(Key.Escape);
        await Until(() => cursor.Empty && world.Backpack["wood"] == wood + 6, "Esc letting go of the rest", 2);
        await Click("craft_button");
        await Until(() => workbench.Inventory["wood"] == 7 && world.Backpack["wood"] == wood,
            "the Craft button loading six more Wood on top of the one already in the input slot", 2);
        Require(workbench.Keep == "crate", "Crafting a batch at an idle bench must leave its worker assignment in place.");
        await SplitTo(Named("input_wood")!, BagCell(c => c.TooltipText == ""));
        await Until(() => workbench.Inventory["wood"] == 3 && world.Backpack["wood"] == wood + 4, "a right click on a bench input picking up half of it", 2);
        RemoveThings(Hosted, t => t == workbench); Drop(Hosted, "wood", 4); await CloseWithEsc();
    }

    /// <summary>The output slot of a bench making Wood parts takes Wood parts put on it from the backpack, and refuses a stone.</summary>
    private async Task CheckOutputSlotTakesBackOnlyWhatTheRecipeMakes() {
        await CloseWithEsc();
        var bench = Hosted.Add(ThingKind.Bench, world.Player + new Vector2(-1, 0)); Hosted.SetRecipe(bench, "wood_parts"); Give(Hosted, "wood_parts", 4); Give(Hosted, "stone", 1);
        await ClickOn(bench); await ShowBackpack();
        await PickUp(BagCell(c => c.TooltipText.StartsWith("Wood parts")));
        await Click("output_wood_parts");
        await Until(() => bench.Inventory["wood_parts"] == 4 && cursor.Empty, "Wood parts put on the bench's output slot going back into it", 2);
        await PickUp(BagCell(c => c.TooltipText.StartsWith("Stone")));
        await Click("output_wood_parts");
        Require(bench.Inventory["stone"] == 0 && !cursor.Empty, "The output slot of a bench making Wood parts must refuse a stone.");
        await KeyStroke(Key.Escape);
        await Until(() => cursor.Empty && world.Backpack["stone"] == 1, "Esc letting go of the stone", 2);
        RemoveThings(Hosted, t => t == bench); Drop(Hosted, "stone", 1); await CloseWithEsc();
    }

    /// <summary>Picking a station recipe shows its slots and details without queueing it. The close button or Esc dismisses just the details.</summary>
    private async Task CheckStationRecipeCardChangesSelectionAndShowsDetails() {
        var furnace = Hosted.Add(ThingKind.Furnace, world.Player + new Vector2(1, 0));
        await ClickOn(furnace);
        Require(Named("output_charcoal") != null, "A new stone furnace must open on charcoal.");
        await Click("craft_iron_bar");
        await Until(() => Named("output_iron_bar") != null && panel.Details.Shown != null, "one click selecting iron and showing its details", 2);
        Require(furnace.Keep == "" && furnace.Batches == 0 && furnace.Inventory.Count == 0,
            "Picking a recipe must queue no batches, load no supplies and leave the worker assignment alone.");
        var details = panel.Details.Shown!;
        Require(details.FindChild("tooltip_title", true, false) is Label { Text: "Iron bar" } && details.FindChild("requires", true, false) != null,
            "The details must use the shared title and retain the recipe requirements.");
        Require(HasMouseShortcut(details, "Recipe map", "Alt +"), "The details must show how to open the Recipe map.");
        Require(!HasLabel(details, "Make 1") && !HasLabel(details, "Undo 1") && !HasLabel(details, "Shift = X5") && !HasLabel(details, "Ctrl = X10"),
            "The details must leave the crafting shortcuts on the Craft button.");
        await Click("craft_charcoal");
        await Until(() => Named("output_charcoal") != null && panel.Details.Shown?.FindChild("tooltip_title", true, false) is Label { Text: "Charcoal" },
            "a click on another card showing that recipe's slots and details", 2);
        await Click("recipe_details_close");
        await Until(() => !panel.Details.Visible, "the details' close button closing them", 2);
        await Click("craft_charcoal");
        await Until(() => panel.Details.Visible, "a click on the already selected recipe opening its details again", 2);
        await KeyStroke(Key.Escape);
        await Until(() => !panel.Details.Visible, "Esc closing the details", 2);
        Require(panel.Visible, "Esc must close only the details.");
        RemoveThings(Hosted, t => t == furnace); await CloseWithEsc();
    }

    /// <summary>The Craft button says how to add or remove batches, and shows a station's waiting count beside its progress.</summary>
    private async Task CheckStationCraftButtonShowsItsQueueAndTakesModifiers() {
        int wood = Drop(Hosted, "wood");
        var furnace = Hosted.Add(ThingKind.Furnace, world.Player + new Vector2(1, 0));
        await ClickOn(furnace);
        var craft = (ItemSlot)Named("craft_button")!;
        Require(craft is { Icon: not null, Text: ">>", AccessibilityName: "Craft" },
            "The Craft button must show a hammer and two chevrons with the accessible name Craft.");
        var tooltip = craft.Popup!();
        AddChild(tooltip);
        try {
            Require(tooltip.FindChild("tooltip_title", true, false) is Label { Text: "Craft" }
                && HasMouseShortcut(tooltip, "Make 1") && HasMouseShortcut(tooltip, "Undo 1", right: true)
                && HasLabel(tooltip, "Shift = X5") && HasLabel(tooltip, "Ctrl = X10"),
                "The Craft button's tooltip must name the action and show how to add or remove waiting batches.");
        } finally { tooltip.QueueFree(); }
        Rect2 button = craft.GetGlobalRect(), time = OnPage("batch_time")!.GetGlobalRect(), bar = OnPage("progress")!.GetGlobalRect();
        Require(button.End.Y <= time.Position.Y && time.End.Y <= bar.Position.Y && Mathf.Abs(button.GetCenter().X - bar.GetCenter().X) <= 1,
            "The Craft button must be centered above the time, with the progress bar below.");
        Require(Mathf.IsEqualApprox(button.Size.X, 2 * button.Size.Y), "The Craft button must be twice as wide as it is tall.");
        await Holding(Key.Shift, () => Click("craft_iron_bar"));
        await Until(() => Named("output_iron_bar") != null, "Shift on the iron card selecting iron", 2);
        await Holding(Key.Ctrl, () => Click("craft_charcoal"));
        await Until(() => Named("output_charcoal") != null, "Ctrl on the charcoal card selecting charcoal", 2);
        Require(furnace.Batches == 0, "The modifiers on station recipe cards must leave the queue alone.");
        await Holding(Key.Shift, () => Click("craft_button"));
        await Until(() => CraftButtonQueueCount() == "5", "Shift on Craft showing five batches waiting", 2);
        await Holding(Key.Ctrl, () => Click("craft_button"));
        await Until(() => CraftButtonQueueCount() == "15", "Ctrl on Craft showing ten more batches waiting", 2);
        Require(furnace.Keep == "" && !ShowsChild(Named("craft_charcoal")!, "kept"), "Crafting at a station must leave what workers produce as it is.");
        Require(Named("craft_charcoal")!.FindChild("queued", true, false) == null && panel.FindChildren("queued_*", "", true, false).Count == 0,
            "A station must show its waiting count on the Craft button.");
        await Holding(Key.Shift, () => RightClick("craft_button"));
        await Until(() => CraftButtonQueueCount() == "10", "Shift and right mouse on Craft taking off five batches", 2);

        Give(Hosted, "coal", 1);
        Require(Hosted.LoadFuel(furnace, "coal", 1) == 1 && !furnace.Processing && furnace.Inventory.Count == 0,
            "Ten charcoal batches must wait at the idle furnace with only coal loaded.");
        int coal = furnace.Burner!["coal"];
        await SelectStationRecipe(furnace, "iron_bar");
        Require(furnace.Burner!["coal"] == coal && Hosted.Waiting(furnace, "charcoal") == 0 && CraftButtonQueueCount() == "",
            "Selecting Iron bar must keep the compatible fuel and clear the waiting charcoal batches.");
        RemoveThings(Hosted, t => t == furnace); Give(Hosted, "wood", wood); await CloseWithEsc();
    }

    /// <summary>The hand Craft button queues batches with Shift and Ctrl. It and the queue slot can give back the materials of waiting batches.</summary>
    private async Task CheckHandCraftButtonQueuesAndReturnsWaitingBatches() {
        Give(Hosted, "stone", 32); Settle();
        int stone = world.Backpack["stone"];
        int chisels = world.Backpack["stone_chisel"];
        await KeyStroke(Key.C);
        await DoubleClick("craft_stone_chisel");
        Require(panel.Details.Visible && world.Making == "" && world.Crafting.Count == 0 && world.Backpack["stone"] == stone,
            "A double-click on a recipe card must select it without crafting.");
        await Click("craft_button");
        await Until(() => world.Making == "stone_chisel" && Named("making") != null && Named("queued_stone_chisel") == null,
            "the page showing the first chisel being made with nothing waiting", 2);
        await Click("craft_torch");
        await Until(() => Named("queue_input_wood") != null && world.Making == "stone_chisel", "the torch's materials showing while the chisel is still in progress", 2);
        await Click("craft_stone_chisel");
        await Until(() => Named("queue_input_stone") != null, "the chisel's materials showing again", 2);
        await Holding(Key.Shift, () => Click("craft_button"));
        await Until(() => CraftButtonQueueCount() == "5", "five chisels waiting on the Craft button", 2);
        await Holding(Key.Ctrl, () => Click("craft_button"));
        await Until(() => CraftButtonQueueCount() == "15" && world.Backpack["stone"] == stone - 32
            && Named("queued_stone_chisel")?.GetChildren().OfType<Badge>().First().Text == "15", "fifteen chisels waiting on the Craft button and the queue slot", 2);
        Require(((ItemSlot)Named("queued_stone_chisel")!).TooltipText.EndsWith("\nRight click: Undo 1\nShift = X5\nCtrl = X10\nAlt-click: Recipe map", StringComparison.Ordinal),
            "The queue slot should show the Undo modifiers.");
        await Holding(Key.Shift, () => RightClick("craft_button"));
        await Until(() => CraftButtonQueueCount() == "10" && world.Backpack["stone"] == stone - 22, "Undo by five on Craft returning ten stone", 2);
        await RightClick("queued_stone_chisel");
        await Until(() => CraftButtonQueueCount() == "9" && world.Backpack["stone"] == stone - 20, "Undo on the queue slot returning two stone", 2);
        await Holding(Key.Ctrl, () => RightClick("craft_button"));
        await Until(() => world.Crafting.Count == 0 && world.Backpack["stone"] == stone - 2, "Undo by ten clearing the waiting queue and returning its stone", 2);
        Hosted.Tick(world.Data.Recipes["stone_chisel"].Seconds);
        await Until(() => world.Making == "" && world.Backpack["stone_chisel"] == chisels + 1, "the one active chisel being finished", 2);
        await CloseWithEsc(); Drop(Hosted, "stone", 30); Drop(Hosted, "stone_chisel", 1);
    }

    /// <summary>A different pick can show its slots before a batch of the recipe set to produce starts.</summary>
    private async Task CheckClickingARecipeLeavesWorkerProductionInPlace() {
        var furnace = Hosted.Add(ThingKind.Furnace, world.Player + new Vector2(1, 0)); Hosted.SetRecipe(furnace, "charcoal");
        await ClickOn(furnace);
        await SelectStationRecipe(furnace, "iron_bar");
        Require(furnace.Keep == "charcoal" && ShowsChild(Named("craft_charcoal")!, "kept"),
            "Selecting iron must keep the worker hat on charcoal.");
        Give(Hosted, "wood", 2); Give(Hosted, "coal", 1);
        Hosted.LoadInput(furnace, "wood", 2); Hosted.LoadFuel(furnace, "coal", 1);
        await Until(() => furnace.Making == "charcoal" && Named("output_charcoal") != null, "charcoal starting for the worker assignment and showing its slots again", 2);
        RemoveThings(Hosted, t => t == furnace); await CloseWithEsc();
    }

    /// <summary>With a batch in progress or a finished bar in the output, inspecting charcoal shakes the slots and leaves them on tin.</summary>
    private async Task CheckStationShakesWhileBusyThenTurnsToAnotherRecipe() {
        var furnace = Hosted.Add(ThingKind.Furnace, world.Player + new Vector2(1, 0));
        Give(Hosted, "tin_ore", 2); Give(Hosted, "coal", 1); Give(Hosted, "wood", 2);
        await ClickOn(furnace);
        await SelectStationRecipe(furnace, "tin_bar");
        await Click("craft_button");
        await Until(() => furnace.Processing && Named("input_tin_ore") != null, "the furnace starting tin when Craft is pressed", 2);
        await ExpectStationSelectionBlocked(furnace, "charcoal", "tin_bar", "Charcoal");
        await Until(() => !WorkRow().Shaking, "the slots coming to rest", 2);
        Hosted.Tick(world.Data.Recipes["tin_bar"].Seconds);
        await Until(() => !furnace.Processing && furnace.Inventory["tin_bar"] == 1, "the tin bar coming out", 2);
        // An idle page refreshes a few times a second; one that drew itself again without its slots would never light the bar.
        await Until(() => Named("output_tin_bar") is ItemSlot bar && bar.GetThemeColor(ItemSlot.IconNormal) == Colors.White, "the furnace that has run out of batches still showing the bar in its slot", 2);
        Require(!((ItemSlot)Named("output_tin_bar")!).GetChildren().OfType<Badge>().First().Visible, "A station slot holding one bar must not count it.");
        await ExpectStationSelectionBlocked(furnace, "charcoal", "tin_bar", "Charcoal");
        Require(furnace.Inventory["tin_bar"] == 1 && furnace.Inventory["wood"] == 0, "A rejected selection must leave the tin in the furnace and load no wood.");
        int tin = world.Backpack["tin_bar"];
        await ShowBackpack();
        await Holding(Key.Shift, () => Click("output_tin_bar"));
        await Until(() => furnace.Inventory["tin_bar"] == 0 && world.Backpack["tin_bar"] == tin + 1, "taking the tin bar out into the backpack", 2);
        await SelectStationRecipe(furnace, "charcoal");
        Require(furnace.Inventory["wood"] == 0, "Selecting charcoal must load its wood only when Craft is pressed.");
        RemoveThings(Hosted, t => t == furnace); Drop(Hosted, "tin_bar", 1); Drop(Hosted, "wood", 2); await CloseWithEsc();
    }

    /// <summary>The X goes away once the batch is made and only waits for room in a full output slot.</summary>
    private async Task CheckTheXHidesOnceTheBatchIsMade() {
        var furnace = Hosted.Add(ThingKind.Furnace, ClearSpotNearby());
        Give(Hosted, "tin_ore", 2); Give(Hosted, "coal", 1); Hosted.QueueBatch(furnace, "tin_bar");
        await ClickOn(furnace);
        await Until(() => Named("cancel_batch")?.IsVisibleInTree() == true, "an X over the tin batch", 2);
        furnace.Inventory.Add("tin_bar", furnace.Inventory.SlotRoom("tin_bar"));
        furnace.Progress = Hosted.Data.Recipes["tin_bar"].Seconds;
        await Until(() => Named("cancel_batch")?.IsVisibleInTree() != true, "the X going away over a made batch", 2);
        Require(furnace.Processing, "The made batch must still wait for room in the output slot.");
        RemoveThings(Hosted, t => t == furnace); await CloseWithEsc();
    }

    /// <summary>Releasing an X held across batches cannot cancel the next batch of the same recipe.</summary>
    private async Task CheckHoldingTheXDoesNotCancelTheNextBatch() {
        var furnace = Hosted.Add(ThingKind.Furnace, ClearSpotNearby());
        Give(Hosted, "tin_ore", 4); Give(Hosted, "coal", 2); Hosted.QueueBatch(furnace, "tin_bar", 2);
        await ClickOn(furnace);
        float seconds = Hosted.Data.Recipes["tin_bar"].Seconds;
        await Until(() => furnace.Processing, "the first tin batch starting", 2);
        furnace.Progress = seconds / 2;
        await Until(() => Named("cancel_batch")?.IsVisibleInTree() == true
            && OnPage("progress") is ProgressBar { Value: > .45 }, "the X over the first batch partway through smelting", 2);
        var cancel = Named("cancel_batch")!;
        int first = Shown(furnace).BatchNumber;
        bool clicked = false;
        cancel.Pressed += () => clicked = true;
        var point = await At(cancel);
        await HoldOver(point, point);
        Require(!clicked && furnace.Processing && furnace.BatchNumber == first,
            "The press must start on the first batch and stay down without clicking.");
        // Advance twice before yielding a frame, so the panel never sees the idle furnace between batches.
        furnace.Progress = seconds;
        Hosted.Tick(.01f); Hosted.Tick(.25f);
        int second = furnace.BatchNumber;
        Require(second == first + 1 && furnace.Processing && furnace.Inventory["tin_bar"] == 1,
            "The second batch must start after the first produces its tin bar, while the X is held.");
        await Until(() => Shown(furnace).BatchNumber == second && OnPage("progress") is ProgressBar { Value: > 0 and < .45 },
            "the progress bar resetting to the second batch before releasing the X", 2);
        Require(Named("cancel_batch") == cancel && cancel.IsVisibleInTree(),
            "The same X must stay on screen across both batches.");
        await LetGo(point);
        Require(clicked, "The release must click the X.");
        Require(furnace.Processing && furnace.BatchNumber == second,
            "Releasing the X held from the first batch must not cancel the second batch.");
        RemoveThings(Hosted, t => t == furnace); await CloseWithEsc();
    }

    /// <summary>Wood in the charcoal input blocks selecting iron even with space in the backpack.</summary>
    private async Task CheckStationInputLeftoversBlockRecipeSelection() {
        var furnace = Hosted.Add(ThingKind.Furnace, world.Player + new Vector2(1, 0)); Hosted.SetRecipe(furnace, "charcoal");
        Give(Hosted, "wood", 2); Hosted.LoadInput(furnace, "wood", 2);
        int wood = world.Backpack["wood"];
        await ClickOn(furnace);
        await ExpectStationSelectionBlocked(furnace, "iron_bar", "charcoal", "Iron bar");
        Require(furnace.Inventory["wood"] == 2 && world.Backpack["wood"] == wood,
            "The wood must remain in the furnace when its slots are occupied.");
        RemoveThings(Hosted, t => t == furnace); await CloseWithEsc();
    }

    private async Task CheckTheFuelBarRunsDownForOneCoalAndResetsWithTheNext() {
        var furnace = Hosted.Add(ThingKind.Furnace, world.Player + Vector2.Left);
        Hosted.SetRecipe(furnace, "iron_bar");
        furnace.Burner!.Add("coal", 3);
        await ClickOn(furnace);
        await Until(() => OnPage("fuel_remaining") is ProgressBar { Value: 0 }, "waiting Coal leaving the fuel bar empty", 2);
        furnace.Inventory.Add("iron_ore", 4);
        await Until(() => OnPage("fuel_remaining") is ProgressBar { Value: > .7 } && Shown(furnace).Burner!.Count == 2,
            "one Coal burning while two wait", 3);
        Hosted.Tick(4);
        await Until(() => OnPage("fuel_remaining") is ProgressBar { Value: > 0 and <= .5 } && OnPage("fire_remaining") is Label { Text: "4 s" or "3 s" or "2 s" },
            "the remaining seconds of the first Coal", 2);
        await Until(() => Shown(furnace).Burner!.Count == 1 && OnPage("fuel_remaining") is ProgressBar { Value: > .7 },
            "a fresh fuel bar after the next Coal is used", 6);
        RemoveThings(Hosted, t => t == furnace);
        await CloseWithEsc();
    }

    /// <summary>A cooking table keeps leftover fuel available to take out when its worker recipe no longer burns it.</summary>
    private async Task CheckStationFuelCanBeRemovedAfterTheWorkerRecipeChanges() {
        var table = Hosted.Add(ThingKind.Cooktable, world.Player + new Vector2(1, 0));
        Hosted.SetRecipe(table, "berry_jam"); Give(Hosted, "wood", 1);
        Require(Hosted.LoadFuel(table, "wood", 1) == 1, "The cooking table must start with one wood in the fuel slot.");
        int wood = Hosted.Backpack["wood"];

        await ClickOn(table);
        await OpenWorkers();
        await ChooseProducing("Dough");
        await Until(() => Shown(table).Keep == "dough" && Named("output_dough") != null,
            "the cooking table showing the workers' new Dough recipe", 2);
        await Click("worker_window_close");
        await Until(() => !panel.Workers.Visible, "the Worker assignment window closing", 2);
        Require(Named("fuel")?.IsVisibleInTree() == true, "Dough must still show the wood left in the fuel slot.");
        await ExpectStationSelectionBlocked(table, "flour", "dough", "Flour");

        await ShowBackpack();
        await Holding(Key.Shift, () => Click("fuel"));
        await Until(() => table.Burner!.Count == 0 && world.Backpack["wood"] == wood + 1,
            "the leftover wood moving from the fuel slot to the backpack", 2);
        await SelectStationRecipe(table, "flour");
        RemoveThings(Hosted, t => t == table); Drop(Hosted, "wood", 1); await CloseWithEsc();
    }

    /// <summary>
    /// The hard hat opens the Worker assignment window: what the anvil produces, Nothing at first, over its jobs.
    /// Picking Steel parts puts the hard hat on its card; picking Nothing takes it off and leaves the anvil on steel parts.
    /// </summary>
    private async Task CheckWorkerWindowSetsWhatTheStationProduces() {
        await CloseWithEsc();
        var anvil = Hosted.Add(ThingKind.Anvil, world.Player + new Vector2(1, 0));
        await ClickOn(anvil);
        Require(!panel.Workers.Visible && Named("job_produce") == null, "A station's page must keep its jobs in the closed Worker assignment window.");
        await OpenWorkers();
        Require(OnPage("producing") is OptionButton { Selected: var nothing } picker && picker.GetItemText(nothing) == "Nothing"
            && Named("job_produce") is Button produce && HasLabel(produce, "Produce") && Named("job_haul") != null,
            "A new anvil's window must show it producing Nothing over its Produce and Haul jobs.");
        bool Kept() => ((Control)Named("craft_steel_parts")!.FindChild("kept", true, false)).Visible;
        await ChooseProducing("Steel parts");
        await Until(() => anvil.Keep == "steel_parts" && Kept(), "picking Steel parts putting the hard hat on its card", 2);
        await ChooseProducing("Nothing");
        await Until(() => anvil.Keep == "" && !Kept(), "picking Nothing taking the hard hat off", 2);
        Require(Named("input_steel_bar") != null && Named("craft_steel_parts")!.GetThemeStylebox("normal") == Style.PlateSelected,
            "An anvil producing Nothing must stay on steel parts, its card outlined and its slots on the page.");
        await Click("worker_window_close");
        await Until(() => !panel.Workers.Visible, "the window's close button closing it", 2);
        RemoveThings(Hosted, t => t == anvil); await CloseWithEsc();
    }

    /// <summary>
    /// The Craft button at an anvil walks the player half a metre inside its reach on the side they come from, even from within reach.
    /// A stone furnace works by itself, so Craft leaves the player where they are.
    /// </summary>
    private async Task CheckCraftButtonWalksToTheWorkSpotOfAWorkedStationOnly() {
        await CloseWithEsc();
        var home = world.Player;
        // The anvil reaches 1.45 m from its middle, so 3 m east is out of reach and its spot is .95 m from its middle.
        var anvil = Hosted.Add(ThingKind.Anvil, home + new Vector2(3, 0));
        await ClickOn(anvil);
        Require(Named("output_steel_parts") != null, "The anvil should open on Steel parts.");
        await Click("craft_button");
        await Until(() => world.Player.DistanceTo(home + new Vector2(2.05f, 0)) < .05f, "the player walking up to the west side of the anvil", 7);

        Warp(Hosted, home + new Vector2(3, 1.2f));
        await Until(() => world.Player.DistanceTo(home + new Vector2(3, 1.2f)) < .05f, "the player standing beside the anvil, within reach", 2);
        await Click("craft_button");
        await Until(() => world.Player.DistanceTo(home + new Vector2(3, .95f)) < .05f, "the player stepping onto the anvil's spot on that side from within reach", 4);
        RemoveThings(Hosted, t => t == anvil);
        await CloseWithEsc();

        Warp(Hosted, home);
        var furnace = Hosted.Add(ThingKind.Furnace, home + new Vector2(3, 0));
        await ClickOn(furnace);
        await Click("craft_button");
        // Watch through the delay after which a station that needs a player would pull them in.
        await Seconds(.5f);
        Require(world.Player.DistanceTo(home) < .05f, "A stone furnace's recipe must leave the player where they stand.");
        RemoveThings(Hosted, t => t == furnace);
        await CloseWithEsc();
        Settle();
    }

    /// <summary>A recipe group closes on a click on its heading and opens on the next, on the crafting menu and on a station alike.</summary>
    private async Task CheckRecipeGroupsCloseAndOpenOnAClick() {
        await CloseWithEsc();
        await KeyStroke(Key.C);
        Require(Named("craft_wood_parts") != null && Named("craft_stone_chisel") != null, "The crafting menu must open with its groups showing their recipes.");
        Require(Named("group_Materials")!.GetGlobalRect().Position.Y < Named("group_Tools")!.GetGlobalRect().Position.Y,
            "The Materials heading must be above Tools.");
        await Click("group_Materials");
        await Until(() => Named("craft_wood_parts") == null && Named("craft_stone_chisel") != null, "a click on the Materials heading hiding its recipes only", 2);
        var furnace = Hosted.Add(ThingKind.Furnace, world.Player + new Vector2(1, 0)); Hosted.SetRecipe(furnace, "iron_bar");
        await ClickOn(furnace);
        // A stone furnace producing iron is on it, and its group opens with the page.
        Require(Named("craft_iron_bar") != null, "A station's page must open the group of what it is making, closed or not.");
        await Click("group_Materials");
        await Until(() => Named("craft_iron_bar") == null && ShowsChild(Named("group_Materials")!, "kept"), "the closed group wearing the hard hat of the recipe it hides", 2);
        await Click("group_Materials");
        await Until(() => Named("craft_iron_bar") != null, "a second click opening the group again", 2);
        RemoveThings(Hosted, t => t == furnace); await CloseWithEsc();
    }

    /// <summary>
    /// A bench's tool slots sit in a window of their own beside its page. A recipe's popup says where its tool is:
    /// not available, in the backpack, which works for the player alone, or available once slotted.
    /// </summary>
    private async Task CheckBenchShowsItsToolsBesideThePageAndWhereARecipesToolIs() {
        await CloseWithEsc(); Drop(Hosted, "stone_chisel", world.Backpack["stone_chisel"]);
        var workbench = Hosted.Add(ThingKind.Bench, world.Player + new Vector2(-1, 0));
        await ClickOn(workbench);
        var slot = panel.ToolsWindow.FindChild("tool_chisel", true, false) as ItemSlot;
        Require(panel.ToolsWindow.Visible && slot != null && HasLabel(panel.ToolsWindow, "Available tools") && HasLabel(panel.ToolsWindow, "Empty"), "A bench must show its empty tool slots in the Tools window beside its page.");
        Require(panel.ToolsWindow.GetGlobalRect().End.X <= panel.GetGlobalRect().Position.X, "The Tools window must stand left of the page.");
        string ToolState() => PopupLabel("wood_parts", "tool_state");
        Require(ToolState() == "not available", "With no chisel anywhere a bench recipe's popup must say so.");
        Give(Hosted, "stone_chisel", 1);
        await Until(() => ToolState() == "in your backpack", "a carried chisel at a bench with an empty slot showing as in the backpack", 2);
        await ShowBackpack();
        var chisel = await ShownBagCellOf("stone_chisel");
        await Holding(Key.Shift, () => Click(chisel));
        await Until(() => world.BenchTool(workbench, "chisel") == "stone_chisel" && HasLabel(panel.ToolsWindow, "Stone chisel"), "Shift on the carried chisel slotting it, named in the Tools window", 2);
        Require(ToolState() == "available", "A slotted chisel must show as available.");
        RemoveThings(Hosted, t => t == workbench); await CloseWithEsc();
        Require(!panel.ToolsWindow.Visible, "The Tools window must close with the page.");
    }

    /// <summary>A recipe list that has scrolled keeps its place when selecting another recipe turns the station and makes the page draw again.</summary>
    private async Task CheckRecipeListKeepsItsPlaceWhenThePageDrawsAgain() {
        await CloseWithEsc();
        // A bench that is making something shows its work under the list; moved down the screen, the page leaves the list too little room for all its recipes.
        var workbench = Hosted.Add(ThingKind.Bench, world.Player + new Vector2(-1, 0)); Hosted.SetRecipe(workbench, "wood_parts");
        await ClickOn(workbench);
        await MoveWindow(panel, new Vector2(0, 150));
        ScrollContainer List() => (ScrollContainer)panel.FindChild("recipe_list", true, false);
        await Until(() => List().GetVScrollBar().MaxValue > List().Size.Y, "the bench's recipes outgrowing the room the page leaves them", 2);
        await Wheel((layer.Transform * List().GetGlobalRect()).GetCenter());
        int scrolled = List().ScrollVertical;
        Require(scrolled > 0, "The wheel must scroll the recipe list.");
        var card = panel.FindChildren("craft_*", "Button", true, false).OfType<Control>().First(c => c.Name != "craft_wood_parts" && List().GetGlobalRect().Encloses(c.GetGlobalRect()));
        string recipe = card.Name.ToString()["craft_".Length..];
        var before = List();
        await Click(card.Name.ToString());
        // Every frame until it is back in place, the new list is out of sight or already where the old one was scrolled to.
        await Until(() => {
            var list = List();
            Require(list == before || list.Modulate.A == 0 || list.ScrollVertical == scrolled, "A list drawn again must not show from the top before it goes back to where the old one was scrolled to.");
            return list != before && list.ScrollVertical == scrolled && list.Modulate.A > 0;
        }, "the redrawn recipe list showing at its previous scroll position", 3);
        Require(Hosted.Selected(workbench) == recipe && Named($"output_{world.Data.Recipes[recipe].Output}") != null && List() != before && List().ScrollVertical == scrolled,
            "The card must turn the bench to the recipe on the page, and the list drawn again must go back to where the old one was scrolled to.");
        RemoveThings(Hosted, t => t == workbench); await CloseWithEsc();
    }

    /// <summary>Opening crafting leaves the recipe map on its own button in the bottom bar.</summary>
    private async Task CheckCraftingLeavesTheRecipeMapOnTheBottomBar() {
        await KeyStroke(Key.C);
        Require(ShownPage() == "Crafting" && Named("open_map") == null, "Crafting should open without a recipe map button.");
        Require(hotbar.FindChild("map", true, false) is Button map && map.IsVisibleInTree(), "The bottom bar should still offer the recipe map.");
        await CloseWithEsc();
    }

    /// <summary>The bottom bar opens the map directly from the world, with every item once and those the settlement has had drawn as known.</summary>
    private async Task CheckRecipeMapOpensFromTheBottomBarAndShowsEveryItemOnce() {
        await CloseWithEsc();
        var map = hotbar.FindChild("map", true, false) as Button;
        Require(map != null, "The bottom bar must offer a recipe map icon.");
        await Click(map!);
        Require(recipeMap.Visible && !panel.Visible && !bag.Visible, "The icon must open the recipe map directly from the world.");
        Require(recipeMap.FindChild("map_stations", true, false) == null, "The map must open without the station-cost row.");
        Require(world.Data.Items.Keys.Where(id => world.Data.MapEntryOf(id) == id).All(id => recipeMap.FindChildren($"map_{id}", "", true, false).Count == 1), "Every item must be on the map once.");
        Require(recipeMap.NodeOf("steel_axe")!.State == MapState.Made && recipeMap.NodeOf("canned_jam")!.State == MapState.Undiscovered, "The axe the settlement started with must be drawn as known, and jam nobody has canned as undiscovered.");
        Require(HasLabel(recipeMap, "Made before") && HasLabel(recipeMap, "Not made yet") && HasLabel(recipeMap, "Undiscovered") &&
            HasLabel(recipeMap, "Required tool") && HasLabel(recipeMap, "Additional resources"), "The map must label the looks of its cards and the marks for tools and resources.");
        await KeyStroke(Key.Escape);
        Require(!recipeMap.Visible && !panel.Visible && !bag.Visible, "Escape must close the map and return to the world.");
    }

    /// <summary>Alt-clicking the backpack's wood opens its details without picking it up and returns to the backpack on Escape.</summary>
    private async Task CheckAltClickBackpackItemOpensItsRecipeMapEntry() {
        Give(Hosted, "wood", 1); Settle();
        await KeyStroke(Key.Tab);
        int count = world.Carried("wood");
        await Click(BagCellOf("wood"), alt: true);
        await Until(() => recipeMap.Visible && recipeMap.Chosen == "wood", "the backpack's wood highlighted on the recipe map", 2);
        Require(HasLabel(recipeMap.NodeOf("wood")!, "Split Logs"), "the Wood card should show its short source caption");
        Require(HasLabel((Node)recipeMap.FindChild("map_details", true, false), "Cut a fallen trunk into Logs and split a grounded Log with an axe") && cursor.Empty && world.Carried("wood") == count,
            "The map should explain how to get wood without picking up or moving the stack.");
        await KeyStroke(Key.Escape);
        Require(!recipeMap.Visible && bag.Visible, "Escape should return to the open backpack.");
        Drop(Hosted, "wood", 1); await CloseWithEsc();
    }

    /// <summary>Alt-clicking an item on the hotbar shows its place on the map without selecting the slot.</summary>
    private async Task CheckAltClickHotbarItemOpensItsRecipeMapEntry() {
        int active = world.ActiveHotbar, slot = active == 0 ? 1 : 0;
        string previous = world.HotbarItem(slot);
        Give(Hosted, "glass_jar"); Settle();
        await KeyStroke(Key.Tab);
        await Carry(BagCellOf("glass_jar"), hotbar.Buttons[slot]);
        await Until(() => world.HotbarItem(slot) == "glass_jar" && !hotbar.Buttons[slot].Disabled,
            "the glass jar appearing on the hotbar", 2);
        await KeyStroke(Key.Key1 + active);
        await CloseWithEsc();
        Require(world.ActiveHotbar == active, "Start with the glass jar's slot inactive.");
        await Click(hotbar.Buttons[slot], alt: true);
        await Until(() => recipeMap.Visible && recipeMap.Chosen == "glass_jar" && recipeMap.NodeOf("glass_jar")!.Lit,
            "the hotbar's glass jar highlighted on the recipe map", 2);
        var rows = (ScrollContainer)recipeMap.FindChild("map_rows", true, false);
        var jar = recipeMap.NodeOf("glass_jar")!;
        await Until(() => rows.GetGlobalRect().Encloses(jar.GetGlobalRect()), "the glass jar scrolling fully into view", 2);
        Require(world.ActiveHotbar == active, "Looking up the jar must not select its hotbar slot.");
        await KeyStroke(Key.Escape);
        SetHotbarSlot(Hosted, slot, previous);
        Drop(Hosted, "glass_jar", 1);
        Settle();
    }

    /// <summary>Alt-clicking a crafting card shows its product without queueing the recipe.</summary>
    private async Task CheckAltClickRecipeShowsTheProductWithoutQueueing() {
        Give(Hosted, "stone", 2); Settle();
        await KeyStroke(Key.C);
        int stone = world.Carried("stone");
        int chisels = world.Carried("stone_chisel");
        await Click("craft_stone_chisel", alt: true);
        await Until(() => recipeMap.Visible && recipeMap.Chosen == "stone_chisel", "the stone chisel highlighted on the recipe map", 2);
        Require(world.Waiting(null, "stone_chisel") == 0 && world.Carried("stone") == stone && world.Carried("stone_chisel") == chisels,
            "Looking up a recipe must not craft it.");
        await KeyStroke(Key.Escape);
        Require(ShownPage() == "Crafting" && !panel.Details.Visible, "Looking up a recipe must return to crafting without selecting the card or opening its details.");
        Drop(Hosted, "stone", 2); await CloseWithEsc();
    }

    /// <summary>Alt-clicking the stone in the active crafting row shows the stone rather than the chisel being made.</summary>
    private async Task CheckAltClickIngredientInTheActiveCraftingRow() {
        Give(Hosted, "stone", 2); Settle();
        await KeyStroke(Key.C);
        int chisels = world.Carried("stone_chisel");
        await Click("craft_stone_chisel");
        await Click("craft_button");
        await Until(() => Named("queue_input_stone") != null && world.Making == "stone_chisel", "the chisel's ingredient slot appearing", 2);
        await Click("queue_input_stone", alt: true);
        await Until(() => recipeMap.Visible && recipeMap.Chosen == "stone", "the active recipe's stone highlighted on the recipe map", 2);
        await KeyStroke(Key.Escape);
        Hosted.Tick(8);
        await Until(() => world.Carried("stone_chisel") == chisels + 1, "the chisel finishing without queueing another", 2);
        Drop(Hosted, "stone_chisel", 1);
        await CloseWithEsc();
    }

    /// <summary>The empty iron-smelting burner shows Coal and opens its map entry.</summary>
    private async Task CheckAltClickTheFuelShownInAnEmptyBurner() {
        var furnace = Hosted.Add(ThingKind.Furnace, world.Player + new Vector2(-1, 0)); Hosted.SetRecipe(furnace, "iron_bar");
        await ClickOn(furnace);
        await Until(() => Named("fuel") is ItemSlot { Icon: not null }, "the empty burner showing Coal", 2);
        await Click("fuel", alt: true);
        Require(recipeMap.Visible && recipeMap.Chosen == "coal" && furnace.Burner!.Count == 0,
            "Alt-clicking Coal in the empty burner must open the Recipe map without loading the burner.");
        await KeyStroke(Key.Escape);
        RemoveThings(Hosted, t => t == furnace); await CloseWithEsc();
    }

    /// <summary>The empty chisel slot shows Stone chisel and opens its map entry.</summary>
    private async Task CheckAltClickTheToolShownInAnEmptyToolSlot() {
        var workbench = Hosted.Add(ThingKind.Bench, world.Player + new Vector2(-1, 0));
        await ClickOn(workbench); await UnrollTools();
        var slot = (ItemSlot)panel.ToolsWindow.FindChild("tool_chisel", true, false);
        await Click(slot, alt: true);
        Require(recipeMap.Visible && recipeMap.Chosen == "stone_chisel" && workbench.Tools!.Count == 0,
            "Alt-clicking Stone chisel in the empty tool slot must open the Recipe map without slotting a tool.");
        await KeyStroke(Key.Escape);
        RemoveThings(Hosted, t => t == workbench); await CloseWithEsc();
    }

    /// <summary>On the recipe map a click on a chip goes to its item and lights it up for a moment, a click on an item shows its details, and Show leaves the map for where it is made.</summary>
    private async Task CheckRecipeMapChipsLightTheirItemAndShowLeadsToTheStation() {
        await CloseWithEsc();
        var workbench = Hosted.Add(ThingKind.Bench, world.Player + new Vector2(-1, 0));
        Achieve(Hosted, "crate", "tin_can", "steel_hammer", HandheldSaw.Item, "planks"); Settle();
        await Click((Button)hotbar.FindChild("map", true, false));
        var coal = recipeMap.NodeOf("coal")!;
        await Click((Control)recipeMap.NodeOf("steel_bar")!.FindChild("also_coal", true, false));
        Require(coal.Lit, "A click on the steel bar's coal chip must light coal up.");
        await Until(() => !coal.Lit, "the light on coal going out again", RecipeMap.LitSeconds + 2);
        await Click((Control)recipeMap.NodeOf("crate")!.FindChild("slot", true, false));
        Require(recipeMap.Chosen == "crate" && ((Label)recipeMap.FindChild("detail_name", true, false)).Text == "Wood crate" && HasLabel((Node)recipeMap.FindChild("map_details", true, false), "6 Wood"), "A click on the crate must show its name and the six Wood it requires.");
        var planks = recipeMap.NodeOf("planks")!;
        Require(planks.FindChild("source", true, false) is Label { Text: "Saw a Log" } source && source.GetLineCount() == 1,
            "The Wood planks card must show the short sawing instruction on one line.");
        await Click((Control)planks.FindChild("slot", true, false));
        Require(HasLabel((Node)recipeMap.FindChild("map_details", true, false), "Saw a grounded Log with a handheld saw"), "Wood planks must show how to saw them from a Log.");
        await Click((Control)recipeMap.NodeOf("tin_can")!.FindChild("slot", true, false));
        // Ten seconds, halved by the bench and divided by the steel hammer's 1.8.
        Require(HasLabel((Node)recipeMap.FindChild("map_details", true, false), "steel hammer · 2.8 s"), "Tin cans must show their time with the steel hammer they require.");
        await Click((Control)recipeMap.NodeOf("crate")!.FindChild("slot", true, false));
        await Click((Control)recipeMap.FindChild("map_show", true, false));
        await Until(() => !recipeMap.Visible && Shows(workbench) && Named("craft_crate") != null, "Show leaving the map for the bench's page with the crate on it", 2);
        RemoveThings(Hosted, t => t == workbench); await CloseWithEsc();
    }

    /// <summary>
    /// The game goes on under the open recipe map: time passes, an undiscovered item or a building not built yet that is
    /// first made or built meanwhile says so, and a held walking key leaves the player in place.
    /// </summary>
    private async Task CheckGameGoesOnUnderTheOpenRecipeMap() {
        await CloseWithEsc();
        await KeyStroke(Key.C);
        await Click((Button)hotbar.FindChild("map", true, false));
        var stew = recipeMap.NodeOf("canned_meat_stew")!;
        Require(stew.State == MapState.Undiscovered, "Canned stew nobody has made must be drawn as undiscovered.");
        float opened = world.Time;
        await Until(() => !view.Paused && world.Time > opened + .2f, "time passing under the open map", 2);
        await Click((Control)stew.FindChild("slot", true, false));
        Achieve(Hosted, "canned_meat_stew");
        await Until(() => stew.State == MapState.Made, "the selected stew turning to made before on the open map", 2);
        var details = (Node)recipeMap.FindChild("map_details", true, false);
        Require(HasLabel(details, "Made before"), "The stew's details must say it was made before.");
        var furnace = recipeMap.NodeOf("reinforced")!;
        Require(furnace.State == MapState.NotMade, "A reinforced furnace nobody has built must be drawn as not built yet.");
        await Click((Control)furnace.FindChild("slot", true, false));
        Require(HasLabel(details, "Not built yet"), "The reinforced furnace's details must say it is not built yet.");
        Achieve(Hosted, "reinforced");
        await Until(() => furnace.State == MapState.Made && HasLabel(details, "Built before"),
            "the selected reinforced furnace turning from not built yet to built before on the open map", 2);
        var stood = world.Player;
        await Holding(Key.D, () => Seconds(.3));
        Require(world.Player.DistanceTo(stood) < .01f, "A walking key held under the map must not move the player.");
        await KeyStroke(Key.Escape);
        Require(!recipeMap.Visible && ShownPage() == "Crafting", "Escape must leave the previous panel open.");
        await CloseWithEsc();
    }

    /// <summary>
    /// A new anvil's page shows steel bars in, steel parts out and, beside it, an empty steel hammer slot.
    /// Shift on a wooden mallet leaves it in the backpack with nothing said, Shift on a steel hammer slots it onto the
    /// stand, and Ctrl on a backpack bar loads them; the batch time drops from 5 s to 3 s as soon as a steel hammer comes
    /// into the backpack with the page open.
    /// </summary>
    private async Task CheckNewAnvilMakesSteelPartsAndLoadsFromTheBackpack() {
        var anvil = Hosted.Add(ThingKind.Anvil, world.Player + new Vector2(1, 0));
        int steelHammers = Drop(Hosted, "steel_hammer");
        Give(Hosted, "steel_bar", 2); Give(Hosted, "wood_hammer", 1);
        await ClickOn(anvil); await ShowBackpack();
        int mallets = world.Backpack["wood_hammer"];
        Require(Named("input_steel_bar") != null, "A new anvil must show a slot for steel bars.");
        Require(Named("output_steel_parts") != null, "A new anvil must show a slot for steel parts.");
        var slot = panel.ToolsWindow.FindChild("tool_hammer", true, false) as ItemSlot;
        Require(panel.ToolsWindow.Visible && slot != null && slot.TooltipText == $"Steel hammer\nEmpty hammer slot\n{RecipeMap.AltClickHint}",
            $"A new anvil's empty steel hammer slot must name the tool and offer the map lookup, not \"{slot?.TooltipText}\".");
        Require(view.PropOf(anvil.Id) is AnvilProp { Hammer.Shown: null }, "A new anvil must have no hammer lying on its stand.");
        await Holding(Key.Shift, () => Click(BagCell(c => c.TooltipText.StartsWith("Wooden mallet"))));
        Require(world.BenchTool(anvil, "hammer") == null && world.Backpack["wood_hammer"] == mallets, "The anvil's hammer slot must refuse a wooden mallet.");
        Require(!messages.Shown.ToArray().Any(text => text.Contains("mallet", StringComparison.OrdinalIgnoreCase) || text.Contains("hammer", StringComparison.OrdinalIgnoreCase)),
            $"Shift on a wooden mallet at the anvil must say nothing, not \"{string.Join(" / ", messages.Shown.ToArray())}\".");
        Require((panel.FindChild("batch_time", true, false) as Label)?.Text == "5 s", $"An anvil with no steel hammer at hand must show its 5 s batch time, not {(panel.FindChild("batch_time", true, false) as Label)?.Text}.");
        // A steel hammer coming into the backpack while the page is open speeds the batch up for the player.
        // The steel hammer works 1.8 times as fast: 5 s / 1.8 is 2.8 s, shown as 3 s.
        Give(Hosted, "steel_hammer", 1);
        await Until(() => (panel.FindChild("batch_time", true, false) as Label)?.Text == "3 s", "the open anvil page showing the steel hammer's 3 s batch time", 2);
        await Holding(Key.Shift, () => Click(BagCell(c => c.TooltipText.StartsWith("Steel hammer"))));
        await Until(() => world.BenchTool(anvil, "hammer") == "steel_hammer" && view.PropOf(anvil.Id) is AnvilProp { Hammer.Shown: "steel_hammer" },
            "Shift on a steel hammer in the backpack slotting it into the anvil, where it lies on the stand", 2);
        await Holding(Key.Ctrl, () => Click(BagCell(c => c.TooltipText.StartsWith("Steel bar"))));
        await Until(() => world.Backpack["steel_bar"] == 0, "Ctrl on steel bars in the backpack loading them into the anvil", 2);
        RemoveThings(Hosted, t => t == anvil); Drop(Hosted, "steel_bar"); Drop(Hosted, "wood_hammer", 1); await CloseWithEsc();
        if (steelHammers > 0) Give(Hosted, "steel_hammer", steelHammers);
    }

    /// <summary>
    /// A hammer blow at a station lands the hammer's face on its work top as it is heard, wherever the player stands to
    /// work it: the anvil's face and the bench's top stand between 0.75 m and 0.97 m up.
    /// </summary>
    private async Task CheckEveryHammerBlowLandsOnTheStationsWorkTop() {
        var start = Hosted.Player;
        var rig = view.PlayerRig;
        foreach (var (kind, offset) in new[] { (ThingKind.Anvil, new Vector2(-.5f, -1.2f)), (ThingKind.Bench, new Vector2(1.2f, 0)) }) {
            await WarpAndWait(start);
            var thing = Hosted.Add(kind, start + offset);
            if (kind == ThingKind.Anvil) { SlotPlainestTools(Hosted, thing); Give(Hosted, "steel_bar", 1); Hosted.QueueBatch(thing, "steel_parts"); }
            if (kind == ThingKind.Bench) { thing.Tools!.Add("wood_hammer", 1); Give(Hosted, "wood", 6); Hosted.QueueBatch(thing, "crate"); }
            string sound = kind == ThingKind.Anvil ? "anvil_work" : "bench_work";
            int soundsBefore = sounds.Played;
            await Until(() => sounds.Heard(sound, soundsBefore) && view.PlayerMark != null, $"the player working a {kind} {offset} away and its blow heard", 8);
            var end = rig.Root.Transform * rig.Holds(ActorRig.HammerFace);
            float gap = SurfaceGap(view.PropOf(thing.Id)!.Body, end);
            Require(gap < .04f && end.Y is > .73f and < .99f, $"A hammer's face must land on the {kind}'s work top, not {gap:0.00} m off the model at {end.Y:0.00} m up.");
            RemoveThings(Hosted, t => t == thing);
        }
        await CloseWithEsc(); await WarpAndWait(start);
    }
}
