using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static PlayerSteps;
using static SetupSteps;
using static SteelPipeSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunSteelPipeUIChecks() {
        await TestClean(CheckThreeInsulatedPipesShareOneWrap);
        await TestClean(CheckInsulatedPipePlanUpgradesAndBuilds);
        await TestClean(CheckHeldPipePlanTurnsAndCyclesShapes);
        await TestClean(CheckHotbarPipePlanRemovesAndReusesALaidPipe);
        await TestClean(CheckRemoveSelectorKeepsTheOtherLayer);
        await TestClean(CheckLayerButtonSitsBelowTheHealthVial);
        await TestClean(CheckLayerCanSwitchWithAShovelSelected);
        await TestClean(CheckClickingALaidPipeReturnsTheHeldStack);
        await TestClean(CheckOpenPipeReadoutTracksWaterAndFlow);
        await TestClean(CheckPipeJunctionCanBeSelectedByItsArms);
        await TestClean(CheckRiserReachesTheFittedBuildingOnASharedTile);
        await TestClean(CheckPuttingPipesInThePlumbingSlotInstallsAndRefundsThem);
        await TestClean(CheckSprinklersFollowWaterDelivery);
        await TestClean(CheckRepairKeepsThePipeInTheOpeningInBothViews);
    }

    private async Task CheckThreeInsulatedPipesShareOneWrap() {
        var middle = Terrain.TileAt(Hosted.Player) + Vector2I.Down;
        var left = middle + Vector2I.Left;
        var right = middle + Vector2I.Right;
        Give(Hosted, "steel_pipe", 3);
        Give(Hosted, "pipe_insulation", 3);
        Hosted.Construction.Build(ThingKind.InsulatedPipe, left);
        Hosted.Construction.Build(ThingKind.SteelPiping, middle);
        Hosted.Construction.Build(ThingKind.InsulatedPipe, right);
        Settle();
        var layerButton = (Button)ui.FindChild("layer", true, false);
        await Click(layerButton);
        var layer = view.FindChild("Underground", true, false);
        MeshInstance3D Pipe(Vector2I tile) => layer.FindChildren("*", "MeshInstance3D", true, false)
            .Cast<MeshInstance3D>().Single(m => m.GlobalPosition.IsEqualApprox(WorldView.To3(tile, PipeGround.FloorY)));
        static bool Wrapped(MeshInstance3D pipe, float end) => pipe.Mesh.GetFaces().Any(p =>
            Mathf.IsEqualApprox(p.X, end) && p.Y > SteelPipeShape.CenterHeight + .1f);
        var first = Pipe(left);
        var last = Pipe(right);
        Require(!Wrapped(first, .5f) && !Wrapped(last, -.5f), "The wrap should stop short of a bare middle pipe.");
        Hosted.Construction.Build(ThingKind.InsulatedPipe, middle);
        await Until(() => world.SteelPipes.Insulated(middle) && Wrapped(first, .5f) && Wrapped(last, -.5f),
            "the wrap on both neighbors extending to the upgraded pipe", 2);
        var center = Pipe(middle);
        Require(Wrapped(center, -.5f) && Wrapped(center, .5f) && center.GetAabb().Size.Y < first.GetAabb().Size.Y,
            "The middle pipe should join both wraps without rope ties between sections.");
        Require(Hosted.Construction.TakeUpPipe(middle), "The middle pipe should come up on its own.");
        await Until(() => !Wrapped(first, .5f) && !Wrapped(last, -.5f), "the wrap ending at both open ends", 2);
        Require(Hosted.Construction.TakeUpPipe(left) && Hosted.Construction.TakeUpPipe(right), "Both ends should come up.");
        Drop(Hosted, "steel_pipe", 3);
        await Click(layerButton);
    }

    private async Task CheckRepairKeepsThePipeInTheOpeningInBothViews() {
        var home = Hosted.Player;
        var tile = Terrain.TileAt(home + view.FirstPersonForward * 3);
        var pump = Hosted.Add(ThingKind.Pump, tile);
        LayPipe(Hosted, tile);
        PlumbingSteps.PumpFully(Hosted, pump);
        Hosted.Player = home;
        float before = Hosted.Time;
        SkipClock(Hosted, 90.15f * Hosted.Data.DaySeconds - before);
        Hosted.Tick(.1f);
        SkipClock(Hosted, before - Hosted.Time);
        RemoveThings(Hosted, t => t == pump);
        var worker = AddWorker(Hosted, tile + Vector2.Down);
        await Until(() => world.SteelPipes.Broken(tile) && world.Workers.Any(w => w.Id == worker.Id),
            "the burst and the worker reaching the window", 2);
        var layerButton = (Button)ui.FindChild("layer", true, false);
        await Click(layerButton);
        await Click(view.Screen(tile, PipeGround.FloorY + .065f));
        Require(HasLabel(panel, "Burst"), "The damaged tile should show that the pipe has burst.");
        await OpenWorkers();
        await Click("job_repair"); await Click($"duty_{worker.Id}");
        await Until(() => World.HasPipeRepairDuty(worker, tile), "assigning Repair to this pipe", 2);
        await CloseWithEsc();
        await Click(layerButton);
        await KeyStroke(Key.H);
        await Click($"crew_{worker.Id}");
        await Until(() => OnPage("job_0") is Control row && HasLabel(row, "Steel pipe ("), "the worker's bare pipe assignment", 2);
        Give(Hosted, "pipe_insulation");
        Hosted.Construction.Build(ThingKind.InsulatedPipe, tile);
        await Until(() => OnPage("job_0") is Control row && HasLabel(row, "Insulated pipe (")
            && row.GetChildren().OfType<TextureRect>().Any(icon => icon.Texture == Icons.Of("insulated_pipe")),
            "the open assignment updating its pipe name and icon after insulation", 2);
        await CloseWithEsc();
        worker.Tool = "steel_hammer";
        await Until(() => view.WorkerAnimation(worker.Id) == ActorAction.RepairPipe, "the worker crouching over the exposed pipe", 6);
        // Pause the repair so the opening stays the same while changing cameras through the menus.
        Hosted.SetPipeRepairDuty(worker, tile, false);
        await Until(() => world.Workers.Any(w => w.Id == worker.Id && !World.HasPipeRepairDuty(w, tile)),
            "taking away Repair duty before the worker fills the opening", 2);
        var buried = view.FindChild("Underground", true, false).FindChildren("*", "Camera3D", true, false).Cast<Camera3D>().Single();
        var at = WorldView.To3(tile, -.2f);
        Require(buried.UnprojectPosition(at).DistanceTo(view.Screen(tile, at.Y)) < 1, "The overhead view should align the pipe with the opening.");
        await ToggleFirstPersonPreviewInPauseMenu();
        Require(view.FirstPerson && world.SteelPipes.Excavation(Terrain.TileIndex(tile)) == 1
            && buried.UnprojectPosition(at).DistanceTo(view.Screen(tile, at.Y)) < 1, "The pipe should stay in the opening in first person.");
        await ToggleFirstPersonPreviewInPauseMenu();
        worker.Tool = "";
        Hosted.Fire(worker);
        Require(Hosted.Construction.TakeUpPipe(tile), "Taking up the unfinished pipe should close its opening.");
        Drop(Hosted, "steel_pipe");
        Settle();
    }

    private async Task CheckInsulatedPipePlanUpgradesAndBuilds() {
        var tiles = SpotsNearby().Select(Terrain.TileAt).Distinct().Where(t => world.Reaches(t) && Uncovered(view.Screen(t, PipeGround.FloorY)))
            .Take(2).ToArray();
        LayPipe(Hosted, tiles[0], Mathf.Pi / 2, PipeShape.Elbow);
        Give(Hosted, "pipe_insulation", 2);
        Give(Hosted, "steel_pipe");
        Settle();
        await KeyStroke(Key.B);
        await PickUp(Named("build_insulated_pipe")!);
        await Hover(view.Screen(tiles[1], PipeGround.FloorY));
        await KeyStroke(Key.T);
        await Click(view.Screen(tiles[1], PipeGround.FloorY));
        await Until(() => world.SteelPipes.Insulated(tiles[1]) && world.SteelPipes.ShapeAt(tiles[1]) == PipeShape.Tee
            && world.Backpack["steel_pipe"] == 0, "laying a new insulated tee", 3);
        await Click(view.Screen(tiles[0], PipeGround.FloorY));
        await Until(() => world.SteelPipes.Insulated(tiles[0]) && world.SteelPipes.ShapeAt(tiles[0]) == PipeShape.Elbow
            && world.Backpack["pipe_insulation"] == 0, "upgrading the elbow with the last Pipe insulation and no spare steel", 3);
        await Until(() => HasLabel(panel, "Upgrade · Pipe insulation 0/1"), "the open plan showing no pipe insulation left", 2);
        foreach (var tile in tiles) await RightClick(tile, PipeGround.FloorY);
        await Until(() => world.Backpack["steel_pipe"] == 2, "both steel pipes coming back", 3);
        Drop(Hosted, "steel_pipe", 2);
        await CloseWithEsc();
    }

    private async Task CheckHeldPipePlanTurnsAndCyclesShapes() {
        Give(Hosted, "steel_pipe", 3);
        await KeyStroke(Key.B);
        await PickUp(Named("build_steel_piping")!);
        Require(cursor.Plan == "steel_piping", "Clicking a pipe plan should put it on the cursor.");
        var tiles = SpotsNearby().Select(Terrain.TileAt).Distinct()
            .Where(t => world.Construction.PlacementBlock(ThingKind.SteelPiping, t) == null && Uncovered(view.Screen(t, PipeGround.FloorY)))
            .Take(3).ToArray();
        Require(tiles.Length == 3, "The clearing should have three visible tiles for pipes.");
        await Hover(view.Screen(tiles[0], PipeGround.FloorY));
        var ghost = view.FindChild("PipePreview", true, false) as MeshInstance3D;
        Require(view.Layer == Layer.Underground && ghost is { Visible: true } && ghost.Basis.X.X > .999f, "The straight pipe should start with an east-west preview.");
        var soil = view.FindChild("ExcavatedSoil", true, false) as MeshInstance3D;
        Require(soil?.Mesh != null && soil.GetAabb().Position.Y < -.5f && soil.GetAabb().End.Y >= 0,
            "The exposed soil should extend from below the pipes to the original ground level.");
        Require(ghost!.GlobalPosition.DistanceTo(WorldView.To3(tiles[0], PipeGround.FloorY)) < .05f,
            "The preview should sit on the buried tile under the pointer.");
        Require(!cursor.Visible, "Only the buried preview should show while aiming the held pipe plan.");
        await Until(() => HasLabel(modeLabel, "Place steel piping"), "the pipe placement prompts appearing", 2);
        var prompts = modeLabel.FindChildren("*", "Label", true, false).Cast<Label>().Where(l => l.IsVisibleInTree()).Select(l => l.Text);
        var buttons = modeLabel.FindChildren("*", "TextureRect", true, false).Cast<TextureRect>().Where(icon => icon.IsVisibleInTree()).ToArray();
        Require(buttons.Length == 2 && buttons[0].FlipH && !buttons[1].FlipH
            && prompts.SequenceEqual(new[] { "Place steel piping", "- build", "- remove", "R", "- rotate", "T", "- change type" }),
            "Pipe placement should show left and right mouse icons, rotation and type in order under the title.");
        await KeyStroke(Key.R);
        Require(ghost!.Visible && Mathf.Abs(ghost.Basis.X.Z) > .999f, "R should turn the straight pipe preview a quarter turn.");
        await Hover(hotbar.Buttons[0]);
        Require(cursor.Visible && !ghost.IsVisibleInTree(), "Over a hotbar slot the held pipe plan should appear on the cursor.");
        await Hover(view.Screen(tiles[0], PipeGround.FloorY));
        await KeyStroke(Key.T);
        await Click(view.Screen(tiles[0], PipeGround.FloorY));
        await Until(() => world.SteelPipes.ShapeAt(tiles[0]) == PipeShape.Tee, "the selected T-junction going underground", 2);
        Require(world.SteelPipes.RotationAt(tiles[0]) == Mathf.Pi / 2, "The placed T-junction should keep the quarter turn.");
        await KeyStroke(Key.T);
        await Click(view.Screen(tiles[1], PipeGround.FloorY));
        await Until(() => world.SteelPipes.ShapeAt(tiles[1]) == PipeShape.Cross, "the next pipe going underground as a cross junction", 2);
        Require(world.SteelPipes.RotationAt(tiles[1]) == Mathf.Pi / 2, "The next pipe should keep the quarter turn.");
        await KeyStroke(Key.T); await KeyStroke(Key.R);
        await Click(view.Screen(tiles[2], PipeGround.FloorY));
        await Until(() => world.SteelPipes.ShapeAt(tiles[2]) == PipeShape.Elbow && world.SteelPipes.RotationAt(tiles[2]) == Mathf.Pi,
            "the selected elbow turning another quarter turn before going underground", 2);
        await RightClick(tiles[1], PipeGround.FloorY);
        await Until(() => !world.SteelPipes.Laid(tiles[1]) && world.Backpack["steel_pipe"] == 1,
            "right-click returning the cross to the backpack", 2);
        await KeyStroke(Key.T);
        await Click(view.Screen(tiles[1], PipeGround.FloorY));
        await Until(() => world.SteelPipes.ShapeAt(tiles[1]) == PipeShape.Straight, "cycling back to straight and laying the refunded pipe", 2);
        foreach (var tile in tiles) await RightClick(tile, PipeGround.FloorY);
        await Until(() => world.Backpack["steel_pipe"] == 3, "all three pipes returning while still in placement", 2);
        Drop(Hosted, "steel_pipe", 3);
        await CloseWithEsc();
    }

    private async Task CheckHotbarPipePlanRemovesAndReusesALaidPipe() {
        int active = world.ActiveHotbar;
        string saved = world.HotbarItem(8);
        var tile = SpotsNearby().Select(Terrain.TileAt).First(t => world.Reaches(t) && Uncovered(view.Screen(t, PipeGround.FloorY)));
        LayPipe(Hosted, tile); world.SetHotbar(8, "steel_piping");
        await Until(() => world.SteelPipes.Laid(tile), "the pipe reaching the window before removal", 2);
        await KeyStroke(Key.Key9);
        await RightClick(tile, PipeGround.FloorY);
        await Until(() => !world.SteelPipes.Laid(tile) && world.Backpack["steel_pipe"] == 1,
            "taking up a pipe with the hotbar plan", 2);
        await KeyStroke(Key.R); await KeyStroke(Key.T);
        await Click(view.Screen(tile, PipeGround.FloorY));
        await Until(() => world.SteelPipes.ShapeAt(tile) == PipeShape.Tee && world.SteelPipes.RotationAt(tile) == Mathf.Pi / 2,
            "building the turned tee with the refunded pipe from the hotbar", 2);
        await RightClick(tile, PipeGround.FloorY); await CloseWithEsc();
        Drop(Hosted, "steel_pipe"); world.SetHotbar(8, saved); world.SelectHotbar(active); Settle();
    }

    private async Task CheckRemoveSelectorKeepsTheOtherLayer() {
        Give(Hosted, "gravel", 4);
        Give(Hosted, world.Data.Buildings[ThingKind.Chest].Cost);
        Settle();
        var tile = SpotsNearby().Select(Terrain.TileAt)
            .First(t => world.GravelPaths.Block(t) == null && world.Construction.PlacementBlock(ThingKind.Chest, t) == null
                && Uncovered(view.Screen(t)) && Uncovered(view.Screen(t, .4f)) && Uncovered(view.Screen(t, PipeGround.FloorY)));
        Hosted.Construction.Build(ThingKind.GravelPath, tile);
        var chest = Hosted.Construction.Build(ThingKind.Chest, tile);
        Require(chest != null, "The chest should be built over the gravel path.");
        LayPipe(Hosted, tile);
        await Until(() => world.SteelPipes.Laid(tile) && world.GravelPaths.Laid(tile) && world.Find(chest.Id) != null,
            "the pipe, gravel and chest reaching the window together", 2);

        await KeyStroke(Key.B);
        await Click("remove");
        await RightClick(tile);
        await Hover(view.Screen(tile, PipeGround.FloorY));
        Require(view.Layer == Layer.Underground && view.RemovalShown.Pipe == tile, "Underground removal should mark the pipe beneath the chest.");
        await Click(view.Screen(tile, PipeGround.FloorY));
        await Until(() => !world.SteelPipes.Laid(tile), "the pipe coming up from beneath the chest", 2);
        Require(world.Find(chest!.Id) != null && world.GravelPaths.Laid(tile), "Taking up the pipe should leave the chest and gravel on the surface.");
        Require(world.Backpack["steel_pipe"] == 1, "Taking up the pipe should return it to the backpack.");

        Hosted.Construction.Build(ThingKind.SteelPiping, tile);
        await RightClick(tile);
        await ClickOn(chest);
        await Until(() => world.Find(chest.Id) == null, "the chest coming down after returning to the surface", 2);
        Require(world.SteelPipes.Laid(tile) && world.GravelPaths.Laid(tile), "Taking down the chest should leave both tiles underneath it.");
        await Hover(view.Screen(tile));
        Require(view.Layer == Layer.Surface && view.RemovalShown.Tile == tile, "Surface removal should mark the gravel above the pipe.");
        await Click(view.Screen(tile));
        await Until(() => !world.GravelPaths.Laid(tile), "the gravel coming up from above the pipe", 2);
        Require(world.SteelPipes.Laid(tile), "Taking up the gravel should leave the pipe in the ground.");

        Hosted.Construction.TakeUpPipe(tile);
        Drop(Hosted, "steel_pipe"); Drop(Hosted, "gravel", 4); Drop(Hosted, "wood", 8);
        await KeyStroke(Key.Escape); await CloseWithEsc();
    }

    private async Task CheckPipeJunctionCanBeSelectedByItsArms() {
        await CloseWithEsc();
        var tile = SpotsNearby().Select(Terrain.TileAt)
            .First(t => world.Reaches(t) && !world.SteelPipes.Laid(t) && Uncovered(view.Screen(t, PipeGround.FloorY)));
        LayPipe(Hosted, tile, shape: PipeShape.Cross);
        await Until(() => world.SteelPipes.ShapeAt(tile) == PipeShape.Cross, "the pipe junction reaching the window", 2);
        var layer = (Button)ui.FindChild("layer", true, false);
        await Click(layer);
        Require(view.Layer == Layer.Underground, "Layer must make the junction visible.");
        float pipeHeight = PipeGround.FloorY + .065f;
        await Click(view.Screen((Vector2)tile + new Vector2(.3f, .3f), pipeHeight));
        Require(!panel.Visible, "Bare ground between two arms must leave the pipe readout closed.");
        await Click(view.Screen((Vector2)tile + new Vector2(.35f, 0), pipeHeight));
        Require(panel.Selection.Pipe == tile && ShownPage() == "Steel pipe", "Clicking an arm must open the junction readout.");
        await Click(layer);
        Hosted.Construction.TakeUpPipe(tile);
        Drop(Hosted, "steel_pipe");
        Settle();
    }

    private async Task CheckLayerButtonSitsBelowTheHealthVial() {
        await Until(() => ui.FindChild("layer", true, false) is Button { Size.Y: > 0 } && needsPlate.Size.Y > 0,
            "the Layer button and status bar taking their size", 2);
        var layerControl = ui.FindChild("layer", true, false) as Button;
        Require(layerControl is { Visible: true }, "The HUD should offer a visible Layer button.");
        var switchBounds = layerControl!.GetGlobalRect();
        float healthCenter = needsPlate.Health.GetGlobalRect().GetCenter().X;
        Require(switchBounds.Position.Y >= needsPlate.GetGlobalRect().End.Y
            && switchBounds.Position.X <= healthCenter && healthCenter < switchBounds.End.X,
            "The Layer button should be below the health end of the status bar.");
    }

    /// <summary>Layer hides the shovel outline underground and restores it on the surface.</summary>
    private async Task CheckLayerCanSwitchWithAShovelSelected() {
        int active = world.ActiveHotbar;
        string previous = world.HotbarItem(8);
        Give(Hosted, "steel_shovel", 1);
        SetHotbarSlot(Hosted, 8, "steel_shovel");
        await Until(() => world.HotbarCount(8) > 0, "a shovel binding to the ninth slot", 2);
        await KeyStroke(Key.Key9);
        var at = SpotsNearby().First(p => world.Construction.PlacementBlock(ThingKind.Hole, p) == null && Uncovered(view.Screen(p)));
        await Hover(view.Screen(at));
        Require(view.Layer == Layer.Surface && view.PlacementGhost != null, "The selected shovel should show a dig outline on the surface.");
        var layerControl = (Button)ui.FindChild("layer", true, false);
        await Click(layerControl);
        await Hover(view.Screen(at));
        Require(view.Layer == Layer.Underground && view.PlacementGhost == null, "Layer should stay underground with the shovel still selected.");
        await Click(layerControl);
        await Hover(view.Screen(at));
        Require(view.Layer == Layer.Surface && view.PlacementGhost != null, "Returning to the surface should restore the selected shovel's outline.");
        SetHotbarSlot(Hosted, 8, previous);
        world.SelectHotbar(active);
        Drop(Hosted, "steel_shovel", 1);
        await Until(() => world.HotbarItem(8) == previous && player.Mode is ClickMode.Normal,
            "the original hotbar slot returning and the shovel's dig mode ending", 2);
    }

    private async Task CheckClickingALaidPipeReturnsTheHeldStack() {
        var tile = SpotsNearby().Select(Terrain.TileAt)
            .First(t => world.Reaches(t) && !world.SteelPipes.Laid(t) && Uncovered(view.Screen(t, PipeGround.FloorY)));
        LayPipe(Hosted, tile, Mathf.Pi / 2);
        var layerControl = (Button)ui.FindChild("layer", true, false);
        await Click(layerControl);
        Require(view.Layer == Layer.Underground && layerControl.ButtonPressed, "Layer should switch from the surface to the underground view.");
        Give(Hosted, "wood", 1);
        await KeyStroke(Key.Tab);
        await PickUp(BagCellOf("wood"));
        var farEnd = (Vector2)tile + Vector2.Up * .44f;
        await Click(view.Screen(farEnd, PipeGround.FloorY + .1f));
        Require(view.Layer == Layer.Underground && ShownPage() == "Steel pipe" && world.SteelPipes.Laid(tile),
            "Clicking the far end of the visible pipe should open its readout and keep it laid.");
        await Until(() => cursor.Empty, "opening the pipe returning held wood to its stack", 2);
        Drop(Hosted, "wood", 1);
        await Click(layerControl);
        Require(view.Layer == Layer.Surface && !layerControl.ButtonPressed && !panel.Visible, "Returning to the surface should close the pipe readout.");
        Hosted.Construction.TakeUpPipe(tile);
        Drop(Hosted, "steel_pipe", 1);
        Settle();
    }

    /// <summary>An open pipe readout and its mesh follow the same pipe from empty through wet, full, settled water and drained.</summary>
    private async Task CheckOpenPipeReadoutTracksWaterAndFlow() {
        var home = world.Player;
        var bank = Terrain.WaterPoint(Terrain.Lake + Vector2.Up * 25);
        var tile = Terrain.TileAt(bank + Vector2.Down * 1.1f);
        var pump = Hosted.Add(ThingKind.Pump, tile);
        await WarpAndWait(pump.ToWorld(World.BellowsStand));
        var tankTile = tile + Vector2I.Up * 2;
        var tank = Hosted.Add(ThingKind.Barrel, tankTile);
        LayPipe(Hosted, tile, Mathf.Pi / 2);
        var layerControl = (Button)ui.FindChild("layer", true, false);
        await Click(layerControl);
        await Click(view.Screen(tile, PipeGround.FloorY + .1f));
        Require(HasLabel(panel, "Empty · 0/1 L") && HasLabel(panel, "0 L/s"), "A dry pipe should show no water and zero available flow.");

        var pipe = ModelSteps.AllMeshes(view.FindChild("Underground", true, false)!)
            .Single(mesh => mesh.Position == WorldView.To3(tile));
        var empty = (StandardMaterial3D)pipe.MaterialOverride;
        Hosted.Pump(pump);
        Hosted.Tick(.1f);
        await Until(() => world.PipeReading(tile).Liters is > 0 and < 1 && pipe.MaterialOverride != empty,
            "the one pipe taking its first water and changing color", 2);
        var wet = (StandardMaterial3D)pipe.MaterialOverride;
        Require(wet.AlbedoColor.B > wet.AlbedoColor.G && wet.AlbedoColor.Luminance < empty.AlbedoColor.Luminance * .8f,
            $"A partly filled pipe should turn visibly darker blue, went from {empty.AlbedoColor} to {wet.AlbedoColor}.");
        LayPipe(Hosted, tile + Vector2I.Up, Mathf.Pi / 2);
        LayPipe(Hosted, tankTile, Mathf.Pi / 2);
        for (int i = 0; i < 10; i++) Hosted.Pump(pump);
        Hosted.Tick(.65f);
        await Until(() => HasLabel(panel, "Full · 1/1 L") && HasLabel(panel, "5 L/s"),
            "the inspected pipe filling and displaying five liters per second", 2);
        Hosted.Tick(11);
        await Until(() => HasLabel(panel, "Full · 1/1 L") && HasLabel(panel, "0 L/s"),
            "the inspected pipe retaining its water after its supply stops", 2);

        Require(pipe.MaterialOverride == wet, "Standing water should keep its blue color after pressure falls to zero.");
        PlumbingSteps.InstallPlumbing(Hosted, tank);
        Hosted.Tick(.1f);
        await Until(() => HasLabel(panel, "Empty · 0/1 L") && pipe.MaterialOverride == empty,
            "a drained pipe returning to its empty finish", 2);

        await Click(layerControl);
        foreach (var cell in new[] { tile, tile + Vector2I.Up, tankTile }) Hosted.Construction.TakeUpPipe(cell);
        Drop(Hosted, "steel_pipe", 3);
        RemoveThings(Hosted, t => t == pump || t == tank);
        await WarpAndWait(home);
    }

    private async Task CheckSprinklersFollowWaterDelivery() {
        var home = world.Player;
        var tile = Terrain.TileAt(home);
        var farm = Hosted.Add(ThingKind.Farm, tile);
        farm.FarmStage = FarmStage.Growing;
        farm.Inventory.Add(Water.Liquid, Farms.LitersPerDay);
        PlumbingSteps.InstallPlumbing(Hosted, farm);
        await WarpAndWait(home);
        await Until(() => view.PropOf(farm.Id) is { Shown: true }, "the plumbed farm appearing", 2);
        var spray = (MeshInstance3D)view.PropOf(farm.Id)!.Body.FindChild("FarmSpray", true, false)!;
        Require(!spray.IsVisibleInTree(), "Wet soil alone should leave the sprinklers off.");

        var pumpTile = tile + Vector2I.Left * 4;
        var pump = Hosted.Add(ThingKind.Pump, pumpTile);
        for (int x = pumpTile.X; x <= tile.X; x++) LayPipe(Hosted, new Vector2I(x, tile.Y));
        PlumbingSteps.PumpFully(Hosted, pump);
        Hosted.Tick(2);
        Warp(Hosted, home);
        await Until(() => spray.IsVisibleInTree(), "water arriving at a full plot switching on its sprinklers", 2);
        Hosted.Construction.TakeUpPipe(tile);
        Hosted.Tick(.1f);
        await Until(() => !spray.IsVisibleInTree(), "cutting the inlet switching the sprinklers off", 2);
        Require(world.Farms.WaterLevel(world.Find(farm.Id)!) > 9, "Water should remain in the soil after the spray stops.");

        for (int x = pumpTile.X; x < tile.X; x++) Hosted.Construction.TakeUpPipe(new Vector2I(x, tile.Y));
        Drop(Hosted, "steel_pipe", tile.X - pumpTile.X + 1);
        RemoveThings(Hosted, t => t == farm || t == pump);
        await WarpAndWait(home);
    }

    private async Task CheckRiserReachesTheFittedBuildingOnASharedTile() {
        Give(Hosted, Barrel.Item, 2);
        var offset = Vector2.One * .45f;
        var tile = SpotsNearby().Select(Terrain.TileAt).First(t => !world.SteelPipes.Laid(t)
            && Hosted.Construction.PlacementBlock(ThingKind.Barrel, t - offset, Barrel.Item) == null
            && Hosted.Construction.PlacementBlock(ThingKind.Barrel, t + offset, Barrel.Item) == null
            && Uncovered(view.Screen(t, -.5f)) && Uncovered(view.Screen(t, -.1f)));
        var first = Hosted.PlaceBarrel(Barrel.Item, tile - offset);
        var second = Hosted.PlaceBarrel(Barrel.Item, tile + offset);
        Require(first != null && second != null, "Both barrels should fit on opposite corners of the same pipe tile.");
        LayPipe(Hosted, tile);
        await Until(() => world.SteelPipes.Laid(tile) && world.Find(first.Id) != null && world.Find(second.Id) != null,
            "the pipe and both barrels reaching the window", 2);
        var layerControl = (Button)ui.FindChild("layer", true, false);
        await Click(layerControl);

        await Hover(view.Screen(tile, -.5f));
        Require(view.PointedPipe == tile, "The shared riser should rise partway toward the two unfitted barrels.");
        await Hover(view.Screen(tile, -.1f));
        Require(view.PointedPipe == null, "Two unfitted barrels should still have a gap above the riser.");
        Give(Hosted, "steel_pipe", 10);
        Require(Hosted.Transfer(Hosted.Backpack, second.PlumbingSlot!, "steel_pipe", 10) == 10, "Ten pipes should fit the second barrel's plumbing.");
        await Until(() => view.PointedPipe == tile, "the riser meeting the fitted barrel despite the unfitted one sharing the tile", 2);

        Hosted.Construction.TakeUpPipe(tile);
        await Until(() => view.PointedPipe == null, "the riser disappearing with the buried pipe", 2);
        await Click(layerControl);
        RemoveThings(Hosted, t => t == first || t == second);
        Drop(Hosted, "steel_pipe", 1);
        Settle();
    }

    private async Task CheckPuttingPipesInThePlumbingSlotInstallsAndRefundsThem() {
        var spot = ClearSpotNearby(.4f);
        var table = Hosted.Add(ThingKind.Cooktable, spot);
        Give(Hosted, "steel_pipe", 12);
        await ClickOn(table);
        var slot = panel.ToolsWindow.FindChild("plumbing_slot", true, false) as ItemSlot;
        Require(slot is { Visible: true }, "The cooking table should show a Plumbing slot beside its page.");
        await UnrollTools(); await ShowBackpack();

        await Carry(BagCellOf("steel_pipe"), slot!);
        await Until(() => world.Find(table.Id)?.PlumbingInstalled == true && world.Backpack["steel_pipe"] == 2,
            "the slot taking ten pipes from the held stack and installing the plumbing", 2);
        if (!cursor.Empty) await KeyStroke(Key.Escape);
        await Holding(Key.Shift, () => Click(slot!));
        await Until(() => world.Find(table.Id)?.PlumbingInstalled == false && world.Backpack["steel_pipe"] == 12,
            "taking the pipes back from the slot and removing the plumbing", 2);
        await Holding(Key.Shift, () => Click(BagCellOf("steel_pipe")));
        await Until(() => world.Find(table.Id)?.PlumbingInstalled == true && world.Backpack["steel_pipe"] == 2,
            "Shift on the backpack stack installing ten pipes", 2);

        await Holding(Key.Shift, () => Click(slot!));
        await Until(() => world.Backpack["steel_pipe"] == 12, "refunding all the installed pipes", 2);
        RemoveThings(Hosted, t => t == table);
        Drop(Hosted, "steel_pipe", 12);
        await CloseWithEsc();
    }
}
