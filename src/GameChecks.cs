using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static ModelSteps;
using static PlayerSteps;
using static CabinSteps;
using static SetupSteps;
using static WorldSteps;
using static WorkerSteps;

namespace ChopChopMeow;

public partial class Game {

    /// <summary>Messages keep clear of the HUD, stack, restart on a repeat, make room by dropping the stalest and fade out.</summary>
    private async Task CheckMessagesStackFadeAndKeepClearOfHud() {
        await CloseWithEsc();
        Require(messages.GetGlobalRect().Position.X > needsPlate.GetGlobalRect().End.X && messages.GetGlobalRect().End.X < ui.Size.X - needsPlate.GetGlobalRect().End.X + 1,
            "Messages must keep clear of the needs plate and stay centred.");
        var shut = messages.GetGlobalRect();
        await KeyStroke(Key.C);
        Require(messages.GetGlobalRect() == shut, "Messages must stay put when a side panel opens, as the view does.");
        await CloseWithEsc();
        messages._Process(60);
        Require(messages.Shown.Length == 0, "Old messages must be gone before the message check.");
        world.Notify!("First"); world.Notify("Second"); messages._Process(3); world.Notify("First");
        Require(messages.Shown.SequenceEqual(new[] { "First", "Second" }), "A repeated message must restart its line instead of stacking again.");
        messages._Process(4.5);
        Require(messages.Shown.SequenceEqual(new[] { "First" }), "Each message must disappear after its own time.");
        world.Notify("Third"); messages._Process(1); world.Notify("First"); world.Notify("Fourth"); world.Notify("Fifth"); world.Notify("Sixth");
        Require(messages.Shown.SequenceEqual(new[] { "First", "Fourth", "Fifth", "Sixth" }), "A full stack must drop the message closest to fading, even when a repeat kept an older line.");
        var lines = messages.GetChildren().OfType<Label>().ToArray();
        Require(lines.Count(l => l.Visible) == 4, "All four stacked messages must show.");
        Require(lines[3].Text == "Sixth", "The newest stacked message must be on the last line.");
        Require(lines.All(l => l.Modulate.A == 1), "Every stacked message must show at full strength.");
        messages._Process(6.5);
        Require(lines[0].Modulate.A is > 0 and < 1, "A message must fade out over its last second.");
        messages._Process(1);
        Require(messages.Shown.Length == 0 && lines.All(l => !l.Visible), "Every message must disappear once its time is up.");
    }
    /// <summary>A filter row shows its items in the order they were added, also after one of them comes off, or comes off and goes back on between two looks of the page.</summary>
    private async Task CheckFilterRowKeepsTheOrderAdded() {
        var chest = await OpenFilters(ThingKind.Chest);
        foreach (string item in new[] { "stone", "planks" }) {
            await Click(Named("filter_add_in")!); await Click(Named($"pick_{item}")!);
            await Until(() => Named($"filter_in_{item}") != null, $"picking {item} adding it to the row", 2);
        }
        await Click(Named("filter_in_stone")!);
        await Until(() => Named("filter_in_stone") == null, "clicking stone taking it off the row", 2);
        await Click(Named("filter_add_in")!); await Click(Named("pick_coal")!);
        await Until(() => FilterEntries("filter_in", "filter_in_").SequenceEqual(["planks", "coal"]), "coal added after stone came off showing after planks", 2);
        // As another player would, between two looks of the page: the row's items stay the same, only their order changes.
        Hosted.SetFilter(chest, "planks", false, false); Hosted.SetFilter(chest, "planks", false, true);
        await Until(() => FilterEntries("filter_in", "filter_in_").SequenceEqual(["coal", "planks"]), "planks taken off and put back at once moving after coal", 2);
        await Click(Named("filters_close")!);
        RemoveThings(Hosted, t => t == chest);
        await CloseWithEsc();
    }

    /// <summary>The autosave comes every five minutes, more than this stage has, so the check asks for it.</summary>
    private async Task CheckAutosaveTellsTheOwner() {
        await CloseWithEsc();
        hosted!.Autosave();
        await Until(() => messages.Shown.Contains("Settlement saved · Autosave."), "the owner hearing about the autosave", 5);
        Require(Saves.SlotUsed(0), "The autosave must write its slot.");
    }

    /// <summary>A save that cannot be written says so and leaves the slot's earlier save as it was.</summary>
    private void CheckFailedSaveKeepsTheSaveBefore() {
        Require(Saves.Write(Hosted, 0).StartsWith("Settlement saved"), "A save must say it was written.");
        // A position that is no number cannot be written as save text.
        // No frame runs before it is put back.
        var stood = Hosted.Player;
        Hosted.Player = new Vector2(float.NaN, 0);
        string said = Saves.Write(Hosted, 0);
        Hosted.Player = stood;
        Require(said.StartsWith("Save failed"), $"A save that cannot be written must say so, not: {said}");
        Require(Saves.Read(world.Data, 0).Error == null, "A failed save must leave the slot's earlier save loadable.");
    }

    /// <summary>The side panel and the backpack drawer move where they are dragged and stay on screen, and open in their usual spots next time.</summary>
    private async Task CheckWindowsMoveByDragAndOpenInTheirUsualSpots() {
        var crates = new[] { Hosted.Add(ThingKind.Crate, world.Player + new Vector2(-1, 0)), Hosted.Add(ThingKind.Crate, world.Player + new Vector2(1, 1)) };
        await ClickOn(crates[0]);
        await Until(() => bag.Visible, "the backpack drawer opening beside the crate", 2);
        var (panelAt, bagAt) = (panel.GlobalPosition, bag.GlobalPosition);
        var (panelBy, bagBy) = (new Vector2(-300, 80), new Vector2(250, -120));
        await MoveWindow(panel, panelBy);
        Require(panel.GlobalPosition.IsEqualApprox(panelAt + panelBy), $"Dragging the side panel must move it with the mouse: from {panelAt} to {panel.GlobalPosition}.");
        await MoveWindow(bag, bagBy);
        Require(bag.GlobalPosition.IsEqualApprox(bagAt + bagBy), $"Dragging the backpack drawer must move it with the mouse: from {bagAt} to {bag.GlobalPosition}.");
        await MoveWindow(bag, new Vector2(-2000, 0));
        Require(bag.GlobalPosition.X == 0, $"The backpack drawer must stop at the left edge of the screen, not at {bag.GlobalPosition.X}.");
        Give(Hosted, "wood", 1);
        await Holding(Key.Shift, async () => await Click(await Showing(1, c => c.TooltipText.StartsWith("Wood"))));
        await Until(() => crates[0].Inventory["wood"] > 0, "the wood reaching the crate", 2);
        Require(panel.GlobalPosition.IsEqualApprox(panelAt + panelBy) && bag.GlobalPosition.X == 0, "Moving items must leave both windows where they were dragged.");
        await ClickOn(crates[1]);
        await Until(() => bag.Visible, "the backpack drawer opening beside the second crate", 2);
        Require(panel.GlobalPosition.IsEqualApprox(panelAt) && bag.GlobalPosition.IsEqualApprox(bagAt), "Another crate's page must open both windows in their usual spots.");
        RemoveThings(Hosted, crates.Contains);
        await CloseWithEsc();
    }

    /// <summary>A panel dragged to the left edge makes room for the filter window, and a press on a well's own surface moves the panel too.</summary>
    private async Task CheckFilterWindowOpensOnScreenBesideAMovedPanel() {
        var chest = Hosted.Add(ThingKind.Chest, world.Player + new Vector2(2, -2));
        await ClickOn(chest);
        await MoveWindow(panel, new Vector2(-4000, 0));
        Require(panel.GlobalPosition.X == 0, $"The side panel must stop at the left edge of the screen, not at {panel.GlobalPosition.X}.");
        await Click(Named("filters")!);
        await Until(() => ShowsChild(panel, "filter_in"), "the filter window opening", 2);
        Require(panel.GlobalPosition.X >= 0, $"The filter window must open on screen beside a panel at the left edge, not at {panel.GlobalPosition.X}.");
        var at = panel.GlobalPosition;
        await MoveWindow((Control)panel.FindChild("filter_in", true, false)!.GetParent(), new Vector2(0, 60));
        Require(panel.GlobalPosition.IsEqualApprox(at + new Vector2(0, 60)), $"Dragging a well in the filter window must move the panel: from {at} to {panel.GlobalPosition}.");
        RemoveThings(Hosted, t => t == chest);
        await CloseWithEsc();
    }

    /// <summary>Each option takes effect at once and shows its choice when the options open again.</summary>
    private async Task CheckOptionsApplyAndKeepTheirChoices() {
        await Click(FindButton(startMenu.Screen, "Options")!);
        var picker = (OptionButton)startMenu.Screen.FindChild("resolution", true, false);
        Require(picker.Selected == Array.IndexOf(StartMenu.Resolutions, new Vector2I(1440, 900)), "Options must show the default resolution before one is chosen.");
        await Choose(picker, 0);
        Require(GetWindow().ContentScaleSize == StartMenu.Resolutions[0], "Choosing a resolution must render at it.");
        // 720 rows against the 900 the interface is laid out for, at 0.8 of its size.
        Require(layer.Scale.IsEqualApprox(Vector2.One * .64f) && ui.Size.IsEqualApprox(new Vector2(2000, 1125)), "Choosing a resolution must keep the interface's share of the screen.");
        var limits = (OptionButton)startMenu.Screen.FindChild("frame_limit", true, false);
        Require(limits.Selected == 0, "The frame rate limit must start on its first choice.");
        Require(limits.GetItemText(0) == "Off", "The frame rate limit's first choice must be Off.");
        Require(Engine.MaxFps == 0, "The engine must start with no frame rate limit.");
        await Choose(limits, 2);
        Require(Engine.MaxFps == 90, "Choosing a frame rate limit must cap the frame rate.");
        var fullscreen = (CheckButton)startMenu.Screen.FindChild("fullscreen", true, false);
        // The headless display these checks run on has no window modes, so the screen filling is checked by playing the real window.
        Require(!fullscreen.ButtonPressed, "The game must start in a window.");
        await Click(fullscreen);
        Require(GetWindow().ContentScaleSize == StartMenu.Resolutions[0], "Switching fullscreen on must keep rendering at the chosen resolution.");
        var counter = (CheckButton)startMenu.Screen.FindChild("fps", true, false);
        var frameRate = (Label)ui.FindChild("frame_rate", true, false);
        Require(counter.ButtonPressed && frameRate.Visible && frameRate.Text.EndsWith(" fps"), "The frame rate counter must start on and show a rate.");
        await Click(counter);
        Require(!frameRate.Visible, "Switching the frame rate counter off must hide it at once.");
        var musicSlider = (HSlider)startMenu.Screen.FindChild("music", true, false);
        Require(musicSlider.Value == 100, "Music must start at full volume.");
        await Click(musicSlider);
        Require(Mathf.IsEqualApprox(sounds.MusicVolume, .5f), "The music slider must set the music volume.");
        async Task ReopenOptions() {
            await KeyStroke(Key.Escape);
            await Click(FindButton(startMenu.Screen, "Options")!);
            picker = (OptionButton)startMenu.Screen.FindChild("resolution", true, false);
            limits = (OptionButton)startMenu.Screen.FindChild("frame_limit", true, false);
            counter = (CheckButton)startMenu.Screen.FindChild("fps", true, false);
            fullscreen = (CheckButton)startMenu.Screen.FindChild("fullscreen", true, false);
            musicSlider = (HSlider)startMenu.Screen.FindChild("music", true, false);
        }
        await ReopenOptions();
        Require(picker.Selected == 0, "Reopened options must show the chosen resolution.");
        Require(limits.Selected == 2, "Reopened options must show the chosen frame rate limit.");
        Require(fullscreen.ButtonPressed, "Reopened options must show fullscreen on.");
        Require(!counter.ButtonPressed, "Reopened options must show the frame rate counter off.");
        Require(musicSlider.Value == 50, "Reopened options must show the chosen music volume.");
        // The later checks measure the screen at the design size.
        await Choose(picker, Array.IndexOf(StartMenu.Resolutions, Settings.DesignSize));
        await Choose(limits, 0);
        Require(Engine.MaxFps == 0, "Turning the frame rate limit off must lift the cap.");
        await Click(fullscreen);
        await ReopenOptions();
        Require(limits.Selected == 0 && !fullscreen.ButtonPressed, "Reopened options must show the choices changed back.");
        await KeyStroke(Key.Escape);
        Require(FindButton(startMenu.Screen, "New game") != null, "Esc in options must return to the start menu.");
    }

    /// <summary>Anti-aliasing offers off, FSR upscaling, FSR at full size and TAA, names the size each draws the world at for the chosen resolution, and keeps its choice.</summary>
    private async Task CheckAntiAliasingChoicesNameTheSizeTheWorldIsDrawnAt() {
        await Click(FindButton(startMenu.Screen, "Options")!);
        var smoothing = (OptionButton)startMenu.Screen.FindChild("anti_aliasing", true, false);
        var picker = (OptionButton)startMenu.Screen.FindChild("resolution", true, false);
        string[] Names() => Enumerable.Range(0, smoothing.ItemCount).Select(smoothing.GetItemText).ToArray();
        Require(Names().SequenceEqual(["Off", "FSR Upscale (964 × 603)", "FSR Native (1440 × 900)", "TAA"]), "Anti-aliasing must offer Off, FSR Upscale and FSR Native with the size they draw at, and TAA.");
        Require(smoothing.Selected == 2 && !GetViewport().UseTaa && GetViewport().Scaling3DMode == Viewport.Scaling3DModeEnum.Fsr2 && GetViewport().Scaling3DScale == 1, "Anti-aliasing must start on FSR Native.");
        await Choose(smoothing, 1);
        Require(!GetViewport().UseTaa && GetViewport().Scaling3DMode == Viewport.Scaling3DModeEnum.Fsr2 && Mathf.IsEqualApprox(GetViewport().Scaling3DScale, .67f), "FSR Upscale must upscale with FSR 2 from two thirds of the render size, without TAA.");
        await Choose(smoothing, 2);
        Require(!GetViewport().UseTaa && GetViewport().Scaling3DMode == Viewport.Scaling3DModeEnum.Fsr2 && GetViewport().Scaling3DScale == 1, "FSR Native must smooth with FSR 2 at full render size, without TAA.");
        await Choose(picker, Array.IndexOf(StartMenu.Resolutions, new Vector2I(1280, 720)));
        Require(Names()[1] == "FSR Upscale (857 × 482)" && Names()[2] == "FSR Native (1280 × 720)", "The FSR choices must name the sizes for a newly chosen resolution.");
        await KeyStroke(Key.Escape);
        await Click(FindButton(startMenu.Screen, "Options")!);
        smoothing = (OptionButton)startMenu.Screen.FindChild("anti_aliasing", true, false);
        Require(smoothing.Selected == 2 && Names()[2] == "FSR Native (1280 × 720)", "Reopened options must show FSR Native chosen, at the chosen resolution.");
        await Choose(smoothing, 0);
        Require(!GetViewport().UseTaa && GetViewport().Scaling3DMode == Viewport.Scaling3DModeEnum.Bilinear && GetViewport().Scaling3DScale == 1, "Turning anti-aliasing off must render at full size without TAA or FSR.");
        await Choose(smoothing, 3);
        Require(GetViewport().UseTaa && GetViewport().Scaling3DMode == Viewport.Scaling3DModeEnum.Bilinear && GetViewport().Scaling3DScale == 1, "Choosing TAA must turn it on at full render size.");
        await Choose(smoothing, 2);
        // The later checks measure the screen at the design size.
        await Choose((OptionButton)startMenu.Screen.FindChild("resolution", true, false), Array.IndexOf(StartMenu.Resolutions, Settings.DesignSize));
        await KeyStroke(Key.Escape);
    }

    /// <summary>The paint filter switch starts on, hides the filter at once when switched off and keeps its choice.</summary>
    private async Task CheckPaintFilterSwitchDrawsTheFilter() {
        await Click(FindButton(startMenu.Screen, "Options")!);
        var paint = (CheckButton)startMenu.Screen.FindChild("paint_filter", true, false);
        Require(paint.ButtonPressed && paintFilter.Visible, "The paint filter must start on.");
        await Click(paint);
        Require(!paintFilter.Visible, "Switching the paint filter off must hide it at once.");
        await KeyStroke(Key.Escape);
        await Click(FindButton(startMenu.Screen, "Options")!);
        paint = (CheckButton)startMenu.Screen.FindChild("paint_filter", true, false);
        Require(!paint.ButtonPressed, "Reopened options must show the paint filter off.");
        await Click(paint);
        Require(paintFilter.Visible, "Switching the paint filter on must draw it again.");
        await KeyStroke(Key.Escape);
    }

    /// <summary>At 4K the interface keeps its share of the screen, and its text is drawn at the size it shows rather than drawn small and stretched.</summary>
    private async Task CheckInterfaceTextIsDrawnAtTheSizeItShows() {
        await Click(FindButton(startMenu.Screen, "Options")!);
        var picker = (OptionButton)startMenu.Screen.FindChild("resolution", true, false);
        await Choose(picker, Array.IndexOf(StartMenu.Resolutions, new Vector2I(3840, 2160)));
        Require(layer.Scale.IsEqualApprox(Vector2.One * 1.92f) && ui.Size.IsEqualApprox(new Vector2(2000, 1125)) && Mathf.IsEqualApprox(GetViewport().GetOversampling(), 1.92f), "At 4K the interface must keep its share of the screen, with text drawn at the size it shows.");
        // The later checks measure the screen at the design size.
        await Choose(picker, Array.IndexOf(StartMenu.Resolutions, Settings.DesignSize));
        Require(layer.Scale.IsEqualApprox(Vector2.One * .8f) && Mathf.IsEqualApprox(GetViewport().GetOversampling(), .8f), "At the design size the interface and its text must be drawn at 0.8.");
        await KeyStroke(Key.Escape);
    }

    /// <summary>Empty save slots cannot load, and New game closes the menu on the welcome page.</summary>
    private async Task CheckNewGameStartsTheWelcomePage() {
        await Click(FindButton(startMenu.Screen, "Load game")!);
        Require(Enumerable.Range(0, Saves.SlotCount + 1).All(n => FindButton(startMenu.Screen, $"{Saves.SlotName(n)} · empty")!.Disabled), "Empty save slots must not be loadable.");
        await Click(FindButton(startMenu.Screen, "Back · Esc")!);
        await Click(FindButton(startMenu.Screen, "New game")!);
        Require(!startMenu.Visible, "New game must close the start menu.");
        Require(!view.Paused, "New game must not leave the game paused.");
        Require(ShownPage() == "A new beginning", "New game must show the welcome page.");
    }
    /// <summary>At a trading post a click on the bank picks up all its coins, and coins put on it pay in.</summary>
    private async Task CheckBankCoinsArePickedUpWholeAndPaidInByPuttingDown() {
        await CloseWithEsc();
        var sign = Hosted.Add(ThingKind.Signpost, world.Player + new Vector2(2, 0));
        int coins = Drop(Hosted, Inventory.Coins);
        Give(Hosted, Inventory.Coins, 40);
        await KeyStroke(Key.Tab);
        var bank = (Control)ui.FindChild("bank", true, false);
        await Carry(BagCell(c => c.TooltipText.StartsWith("Coins")), bank);
        await Until(() => sign.Wages![Inventory.Coins] == 40 && cursor.Empty, "coins put on the bank paying in", 2);
        await PickUp(bank);
        Require(world.Held is { Item: Inventory.Coins, Count: 40 }, "A click on the bank must pick up all its coins.");
        await Click(BagCell(c => c.TooltipText == ""));
        await Until(() => sign.Wages![Inventory.Coins] == 0 && world.Backpack[Inventory.Coins] == 40, "the bank's coins going into the backpack", 2);
        RemoveThings(Hosted, t => t == sign); Drop(Hosted, Inventory.Coins, 40); Give(Hosted, Inventory.Coins, coins); await CloseWithEsc();
    }
    /// <summary>A page about a thing closes when the thing goes, as a recovery box does once it is emptied.</summary>
    private async Task CheckPageClosesWhenWhatItShowsIsGone() {
        await CloseWithEsc();
        var box = Hosted.Add(ThingKind.Grave, world.Player + new Vector2(2, 0)); box.Inventory.Add("wood", 3);
        await ClickOn(box);
        await Until(() => ShownPage() == "Recovery box", "the recovery box's page opening", 3);
        await Click(FindButton(panel, "Take all")!);
        await Until(() => !panel.Visible && view.Selection.Thing == 0, "the page closing once its box is emptied and gone", 3);
        Drop(Hosted, "wood", 3);
    }
    /// <summary>Carried items show as backpack cells, and the HUD heart, stomach and droplet track health, hunger and thirst.</summary>
    private async Task CheckBackpackCellsAndHudIconsTrackStats() {
        await KeyStroke(Key.Tab);
        Give(Hosted, Inventory.Coins, 1200);
        await Until(() => Slots().Count(c => c.TooltipText.StartsWith("Coins")) == 2, "carried coins showing as backpack cells stacking to 1000", 2);
        Drop(Hosted, Inventory.Coins, 1200);
        // A wolf at the player's side, at night, bites on the next tick: the flash needs a hit from the world, not a changed number.
        float healthBefore = world.Health;
        RunUntilNight(Hosted); PlaceWolf(Hosted, new Wolf { Pos = world.Player + Vector2.Right * .5f, Target = world.Me.Id });
        await Until(() => world.Health < healthBefore - 3 && damageEdges.Strength > 0, "a wolf bite flashing the screen edges", 2);
        // A slow frame can let the wolf bite again before it goes, so the heart is matched to the health as it stands.
        RemoveWolves(Hosted, _ => true);
        await Until(() => needsPlate.Health.TooltipText == $"Health {world.Health:0}%" && world.Health < healthBefore - 3, "the HUD heart tracking health", 2);
        RunUntilMorning(Hosted); SetNeeds(Hosted, health: healthBefore);
        Require(!HasLabel(panel, "Hunger") && !HasLabel(panel, "Thirst"), "Hunger and thirst belong to the HUD icons, not the inventory.");
        SetNeeds(Hosted, 40, 70);
        await Until(() => needsPlate.Hunger.TooltipText == "Hunger 40%", "the HUD stomach tracking hunger", 2);
        await Until(() => needsPlate.Thirst.TooltipText == "Thirst 70%", "the HUD droplet tracking thirst", 2);
        Require(needsPlate.Hunger.Visible, "The HUD stomach must show.");
        Require(needsPlate.Thirst.Visible, "The HUD droplet must show.");
        Require(Slots().Count() == world.Backpack.Slots, "The backpack must show one grid cell per slot.");
        Give(Hosted, "berries", 2);
        // Berries may already be carried, so the window shows a berry cell before the two given here reach it.
        int berriesBeforeClick = Hosted.Backpack["berries"];
        await Until(() => world.Backpack["berries"] == berriesBeforeClick && Slots().Any(c => c.TooltipText.StartsWith("Berries")), "carried berries appearing as a grid cell", 2);
        await DoubleClick(Slots().First(c => c.TooltipText.StartsWith("Berries")));
        await Until(() => world.Backpack["berries"] == berriesBeforeClick - 1, "a double click on a berry cell eating one berry", 2);
        Require(cursor.Empty, "A double click on a berry cell must not pick the berries up.");
        await CloseWithEsc();
    }
    /// <summary>A canopy in front of a building fades; one behind it or far away does not.</summary>
    private void CheckForegroundCanopyFadesOnlyOverBuildings() {
        var occluded = new Thing { Kind = ThingKind.Reinforced, Pos = world.Player };
        var foregroundTree = new Thing { Kind = ThingKind.Tree, Pos = world.Player + Vector2.One };
        Require(view.TreeCanopyCoversThing(foregroundTree, occluded), "A foreground canopy overlapping a furnace must fade.");
        foregroundTree.Pos = world.Player - Vector2.One;
        Require(!view.TreeCanopyCoversThing(foregroundTree, occluded), "Trees behind buildings must retain their opacity.");
        foregroundTree.Pos = world.Player + new Vector2(8, -8);
        Require(!view.TreeCanopyCoversThing(foregroundTree, occluded), "A distant tree must not fade for a building.");
    }
    private async void RunUIChecks() {
        try {
            await TestClean(CheckLaunchOpensTheStartMenuWithNoSaveToContinue);
            await RunControlsMenuUIChecks(inGame: false);
            await RunFirstPersonUIChecks(inGame: false);
            await TestClean(CheckOptionsApplyAndKeepTheirChoices);
            await TestClean(CheckAntiAliasingChoicesNameTheSizeTheWorldIsDrawnAt);
            await TestClean(CheckPaintFilterSwitchDrawsTheFilter);
            await TestClean(CheckInterfaceTextIsDrawnAtTheSizeItShows);
            await TestClean(CheckNewGameStartsTheWelcomePage);
            await RunCampfireMusicUIChecks();
            await RunControlsMenuUIChecks(inGame: true);
            await RunPauseMenuUIChecks();
            await RunGoalUIChecks(freshGame: true);
            await RunTunnelUIChecks();
            await RunFirstPersonUIChecks(inGame: true);
            await RunOverheadCameraUIChecks();
            await TestClean(CheckWasdJogsAndShiftSprintsUnlessTooThirsty);
            await TestClean(CheckMessagesStackFadeAndKeepClearOfHud);
            await RunPanelUIChecks();
            await TestClean(CheckCrewCardsSwitchTheWorkerPageBesideTheOverview);
            await TestClean(CheckLowFoodGlowsScreenEdges);
            await RunAudioUIChecks();
            await RunTorchUIChecks();
            await RunCaveUIChecks();
            await TestClean(CheckSoundsFadeWithDistanceFromThePlayerAtAnyZoom);
            await RunGatheringUIChecks();
            await RunReplantingUIChecks();
            await RunFarmUIChecks();
            await RunNettleUIChecks();
            await RunFirebugUIChecks();
            await RunLakeUIChecks();
            await RunDiaryUIChecks();
            await RunLanternUIChecks();
            await RunExplosiveUIChecks();
            await RunDebugChestUIChecks();
            await RunBuildingRemovalUIChecks();
            await RunGravelPathUIChecks();
            await TestClean(CheckPageClosesWhenWhatItShowsIsGone);
            await TestClean(CheckDriverPlaysItsCommandFileAsRealInputAndReportsWhenDone);
            await TestClean(CheckEmptiedCrateGivesWayToTheBackpack);
            await TestClean(CheckHotbarClickMovesItemsIntoAnOpenBuilding);
            await TestClean(CheckABoundStackIsRimmedAndStaysBehindOnCtrl);
            await TestClean(CheckAPressLetGoOverAnotherSlotDoesNothing);
            await TestClean(CheckHeldStackGoesIntoAClickedChestAndBackOnEscOrOpenGround);
            await RunHeldPlanUIChecks();
            await TestClean(CheckBankCoinsArePickedUpWholeAndPaidInByPuttingDown);
            await RunMineUIChecks();
            await RunPierUIChecks();
            await RunSurfaceCrossingUIChecks();
            await RunHudUIChecks();
            await RunFoodEffectUIChecks();
            await RunHotbarUIChecks();
            var chest = await RunBuildingPlacementUIChecks();
            await Test(() => CheckChestMovesSplitsAndFiltersStacks(chest));
            await RunSaveUIChecks(chest);
            await TestClean(CheckLoadEndsClickModeAndSelection);
            await TestClean(CheckLoadEndsCrateLiftUnderWay);
            await TestClean(CheckBackpackCellsAndHudIconsTrackStats);
            await TestClean(CheckPinnedPlayerStaysDownAndDeathCountsDown);
            await RunCabinUIChecks();
            await RunStrawBedUIChecks();
            await TestClean(CheckChangesOutOfSightDoNotReplayWhenSeenAgain);
            await TestClean(CheckFelledTreeBreaksThenCrashesAsItLands);
            await RunTradeUIChecks();
            await TestClean(CheckFilterRowKeepsTheOrderAdded);
            await RunGoalUIChecks(freshGame: false);
            await RunCraftingUIChecks();
            await RunWorkSpotUIChecks();
            await RunBrickworkUIChecks();
            await RunGlassJarUIChecks();
            var furnace = await Test(CheckSteelFurnaceSlotsLoadHeldStacksThenPump);
            await Test(() => CheckPauseFreezesPumpingAttackAndAnimations(furnace));
            Test(CheckForegroundCanopyFadesOnlyOverBuildings);
            await RunWolfUIChecks();
            await RunSwingsUIChecks();
            await RunShotgunUIChecks();
            await RunInventoryUIChecks();
            await TestClean(CheckWindowsMoveByDragAndOpenInTheirUsualSpots);
            await TestClean(CheckFilterWindowOpensOnScreenBesideAMovedPanel);
            await RunSurvivalUIChecks();
            await TestClean(CheckAutosaveTellsTheOwner);
            Test(CheckFailedSaveKeepsTheSaveBefore);
            await TestClean(CheckOthersGlideAndStopWhereTheServerPutThem);
            await TestClean(CheckTickBoxesFollowTheServer);
            await TestClean(CheckLoadRemembersWhatIsOutOfSight);
            await TestClean(CheckWorkerPageFollowsItsJobs);
            await TestClean(CheckWorkerPageShowsWhatEachPlaceIsSetToMake);
            await TestClean(CheckDraggingAJobBelowAnotherMakesItComeAfter);
            await RunStorageUIChecks();
            await RunHaulingUIChecks();
            await TestClean(CheckAWorkersLoadAndToolAreTakenAndGivenOnTheirPage);
            await TestClean(CheckAWorkerHoldingAPackedCrateSaysSoAboveTheirHands);
            await RunBarrelUIChecks();
            await RunBucketUIChecks();
            await RunCrateUIChecks();
            RemoveCheckFiles();
            await TestClean(CheckRestartBuildsFreshModelsForReusedIds);
            await RunWaterPumpUIChecks();
            await RunSteelPipeUIChecks();
            await RunBuildingEffectsUIChecks();
            await TestClean(CheckIntroFilmCoversTheStartMenuUntilEsc);
            GD.Print("UI-TEST PASS"); Quit();
        } catch (Exception e) { GD.PushError(e.ToString()); GetTree().Quit(1); }
    }
}
