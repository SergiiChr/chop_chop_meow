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
    /// <summary>The UI checks of gathering: right-click gathering, loose pieces, berry bushes, and felling and digging up stumps.</summary>
    private async Task RunGatheringUIChecks() {
        await TestClean(CheckClickingAPickedBushSendsTheWorkerToAnotherBush);
        await TestClean(CheckResourceListOpensBesideTheWorkerPage);
        await TestClean(CheckFirstPersonCanAimAtAResourceOrChooseItFromTheList);
        await TestClean(CheckAnAxeBlowBitesTheTrunksSide);
        await TestClean(CheckAPickBlowLandsOnTheRocksFace);
        await TestClean(CheckAShovelBlowDigsInAtTheStumpsFoot);
        await TestClean(CheckRightClickGathersTreeAndHarvestsFarm);
        await TestClean(CheckRightClickGathersAndLeavesASelectedWorkerMarked);
        await TestClean(CheckOneRightClickWalksOverAndPicksUpAWholeLoosePiece);
        await TestClean(CheckBerryBushThinsItsFruitAsItIsPickedAndHidesOnlyTheFruitWhenClean);
        await TestClean(CheckLeavesAreRakedWithACarriedRake);
        await TestClean(CheckATreeCrownKeepsALoosePieceBehindItClickable);
        await TestClean(CheckFelledTreeTopplesOverItsStumpWhichAShovelDigsUp);
        await TestClean(CheckStumpBuiltOverGoesWithoutBeingThrownUp);
    }

    /// <summary>A picked bush still gives a berry-gathering order, and the worker finds the next ripe bush.</summary>
    private async Task CheckClickingAPickedBushSendsTheWorkerToAnotherBush() {
        var home = Hosted.Player;
        var clearing = Terrain.Spawn - Vector2.One * 30;
        RemoveThings(Hosted, t => t.Pos.DistanceTo(clearing) < 12);
        Warp(Hosted, clearing);
        var worker = AddWorker(Hosted, clearing + new Vector2(-2, 2));
        var picked = Hosted.Add(ThingKind.Berries, clearing + new Vector2(1, -1), 0);
        var ripe = Hosted.Add(ThingKind.Berries, picked.Pos + new Vector2(2, -.5f), World.BushBerries);
        Hosted.Look();
        await Until(() => view.PickWorker(view.Screen(worker.Pos, 1))?.Id == worker.Id, "the worker appearing where their model can be clicked", 2);
        await Click(view.Screen(worker.Pos, 1));
        await Click(FindButton(panel, "Gather…")!);
        await Click(await ShownResourceChoice("gather_manual"));
        await KeyStroke(Key.H);
        Require(ShownPage() == "Your crew" && OnPage(ResourceList.GatherButton) == null,
            "The crew overview must open on its own while the player picks a resource.");
        var point = view.Screen(picked.Pos, .35f);
        Require(view.Pick(point)?.Id == picked.Id, "The picked berry bush must be selectable.");
        await Click(point);
        Require(panel.Visible && panel.HeadingTitle.Text == worker.Name,
            "Giving a work order at a picked berry bush must return to the worker's page.");
        await Until(() => World.HasDuty(world.Workers.Single(w => w.Id == worker.Id), ripe.Id, JobKind.Gather),
            "the worker's berry-gathering job moving from the picked bush to the next ripe bush", 3);
        Hosted.Fire(worker);
        RemoveThings(Hosted, t => t == picked || t == ripe);
        await CloseWithEsc();
        await WarpAndWait(home);
    }

    /// <summary>Gather… opens the resource list beside the worker's page, which stays open, and a choice gives the order.</summary>
    private async Task CheckResourceListOpensBesideTheWorkerPage() {
        var home = Hosted.Player;
        var worker = AddWorker(Hosted, home + new Vector2(-2, 2));
        await Until(() => view.PickWorker(view.Screen(worker.Pos, 1))?.Id == worker.Id, "the worker appearing where their model can be clicked", 2);
        await Click(view.Screen(worker.Pos, 1));
        var gather = FindButton(panel, "Gather…")!;
        await Click(gather);
        await Until(() => resourceList.Visible && ResourceChoice("gather_manual")?.GetGlobalRect().HasArea() == true,
            "the resource list laying out its choices beside the worker page", 2);
        Require(modeLabel.GetChildren().OfType<Label>().Any(label => label.IsVisibleInTree() &&
            label.Text == "Click on a resource for a worker to gather. Or choose one from the list."),
            "The gathering prompt must use the approved wording in full.");
        var list = resourceList.GetGlobalRect();
        Require(panel.Visible && resourceList.Visible && ResourceChoice("gather_manual")?.IsVisibleInTree() == true &&
            ResourceChoice("gather_berries")?.IsVisibleInTree() == true,
            "Gather… must open the list, starting with Pick manually, and keep the worker's page open.");
        Require(list.End.X <= panel.GetGlobalRect().Position.X && Mathf.Abs(list.End.Y - gather.GetGlobalRect().End.Y) < 1,
            $"The list must sit left of the page, level with the bottom of Gather…: list {list}, button {gather.GetGlobalRect()}.");
        await KeyStroke(Key.Escape);
        await Until(() => !resourceList.Visible, "Escape closing the resource list", 2);
        Require(!resourceList.Visible && panel.Visible && worker.Jobs.Count == 0,
            "Escape must close the list without giving a work order, leaving the worker's page open.");
        await Click(FindButton(panel, "Gather…")!);
        await Click(await ShownResourceChoice("gather_berries"));
        await Until(() => world.Workers.Single(w => w.Id == worker.Id).Jobs.OfType<Duty>().Any(d => d.Job == JobKind.Gather && d.Kind == ThingKind.Berries),
            "the worker receiving the berry-gathering job from the list", 3);
        await Until(() => !resourceList.Visible, "choosing berries closing the resource list", 2);
        Require(panel.Visible && panel.HeadingTitle.Text == worker.Name && !resourceList.Visible,
            "Choosing berries must keep the worker's page and close the list.");
        Hosted.Fire(worker);
        await CloseWithEsc();
    }

    /// <summary>In first person, Gather… frees the pointer for the list, and Pick manually brings back aiming with the centre dot.</summary>
    private async Task CheckFirstPersonCanAimAtAResourceOrChooseItFromTheList() {
        var home = Hosted.Player;
        var clearing = Terrain.Spawn - Vector2.One * 30;
        RemoveThings(Hosted, t => t.Pos.DistanceTo(clearing) < 12);
        Warp(Hosted, clearing);
        var worker = AddWorker(Hosted, clearing + new Vector2(-2, 2));
        await ToggleFirstPersonPreviewInPauseMenu();
        var originalHeading = view.FirstPersonForward;
        var heading = originalHeading.Rotated(Mathf.Pi / 2);
        var tree = Hosted.Add(ThingKind.Tree, clearing + heading * 4, 12);
        await Until(() => view.PropOf(tree.Id) is { Shown: true }, "the tree appearing in the clearing", 2);
        await KeyStroke(Key.H);
        await Click($"crew_{worker.Id}");
        await Click(FindButton(panel, "Gather…")!);
        await Until(() => resourceList.Visible && !view.MouseLook, "the resource list appearing with the pointer free", 2);
        Require(resourceList.Visible && !view.MouseLook, "Gather… in first person must show the list with the pointer free.");
        await Click(await ShownResourceChoice("gather_manual"));
        await Until(() => view.MouseLook && !panel.Visible && !resourceList.Visible, "Pick manually closing the page and the list for aiming", 2);
        LookAlong(heading);
        await Until(() => view.FirstPersonForward.Dot(heading) > .99f, "turning toward a tree to pick it", 2);
        await Click(GetViewport().GetVisibleRect().GetCenter());
        await Until(() => World.HasDuty(worker, tree.Id, JobKind.Gather), "the worker receiving the tree under the centre dot", 3);

        Require(panel.Visible && panel.HeadingTitle.Text == worker.Name, "Picking the tree must return to the worker's page.");
        await Click(FindButton(panel, "Gather…")!);
        await Click(await ShownResourceChoice("gather_berries"));
        await Until(() => worker.Jobs.OfType<Duty>().Any(d => d.Job == JobKind.Gather && d.Kind == ThingKind.Berries),
            "the worker receiving a berry order chosen with the pointer in first person", 3);

        Hosted.Fire(worker);
        RemoveThings(Hosted, t => t == tree);
        await CloseWithEsc();
        await Until(() => view.MouseLook, "mouse look returning once the worker page closes", 2);
        LookAlong(originalHeading);
        await Until(() => view.FirstPersonForward.Dot(originalHeading) > .999f, "the heading before the gathering check", 2);
        await ToggleFirstPersonPreviewInPauseMenu();
        await WarpAndWait(home);
    }

    /// <summary>Holding the right mouse button fells a tree, cuts the fallen trunk, splits a Log and harvests a ripe farm plot.</summary>
    private async Task CheckRightClickGathersTreeAndHarvestsFarm() {
        var home = Hosted.Player;
        var tree = Hosted.Add(ThingKind.Tree, ClearSpotNearby(.5f), 4);
        int wood = world.Backpack["wood"];
        await Until(() => view.PropOf(tree.Id) is { Shown: true }, "a tree available to fell in the clearing", 3);
        int soundsBefore = sounds.Played;
        var windowPoint = RightPress(tree.Pos, .5f);
        await Until(() => view.PlayerAnimation == ActorAction.SteelChop && sounds.Heard("chop_tree", soundsBefore),
            "holding RMB approaching and chopping a tree with the starting axe and chop sound", 8);
        await Until(() => world.Find(tree.Id) == null, "the axe felling the tree", 8);
        Require(world.Backpack["wood"] == wood, "felling should leave the Wood in the fallen trunk");
        await ReleaseGather(windowPoint);
        var log = await CutSmallFallenTrunk(tree.Id);
        Require(world.Backpack["wood"] == wood, "cutting the fallen trunk should leave its Wood in a grounded Log");
        var logModel = (await Until(() => view.PropOf(log.Id) as HeavyCarryProp, prop => prop is { Shown: true },
            "the grounded Log ready to chop", 2))!;
        var cut = RightPress(log.Pos, .18f);
        await Until(() => world.Find(log.Id) == null && world.Backpack["wood"] == wood + 4, "an axe splitting the Log into Wood", 8);
        var split = await Until(() => logModel.Splitting, motion => motion is { AtStrike: true, ShowingPieces: true },
            "the Log breaking apart on the finishing axe strike", 2);
        var rig = view.PlayerRig;
        var axeHead = rig.Root.GlobalTransform * rig.Holds(ActorRig.AxeHeadPoint);
        Require(split!.Touches(axeHead) && !logModel.Body.Visible, "the axe head must touch the Log when the pieces take its place");
        await ReleaseGather(cut);
        await Until(() => view.Departing == 0, "the split Wood's pieces fading away", 3);
        // Keep the four Wood obtained in this opening gather for the construction checks that follow.
        RemoveThings(Hosted, t => t.Kind == ThingKind.Stump && t.OfTree == tree.Id);
        var farm = Hosted.Add(ThingKind.Farm, world.Player + new Vector2(-3, 3)); farm.FarmStage = FarmStage.Ripe;
        await Until(() => view.PropOf(farm.Id) is { Shown: true }, "the ripe farm plot appearing", 2);
        var farmPoint = GetViewport().GetFinalTransform() * view.Screen(farm.Pos);
        Require(view.Pick(view.Screen(farm.Pos))?.Id == farm.Id, "A farm plot must be picked where it is drawn.");
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Right, ButtonMask = MouseButtonMask.Right, Position = farmPoint, GlobalPosition = farmPoint, Pressed = true });
        await Until(() => farm.Progress > 0, "holding RMB on a ripe farm plot walking over and harvesting by hand", 6);
        await ReleaseGather(farmPoint);
        Require(farm.Progress > 0 && farm.FarmStage == FarmStage.Ripe, "holding RMB on a ripe farm plot must walk over and harvest by hand.");
        RemoveThings(Hosted, t => t == farm);
        await WarpAndWait(home);
    }

    private async Task CheckRightClickGathersAndLeavesASelectedWorkerMarked() {
        var home = Hosted.Player;
        var tree = world.Things.First(t => t.Kind == ThingKind.Tree && t.Pos == Terrain.Spawn + new Vector2(5, 0));
        var worker = AddWorker(Hosted, world.Player + new Vector2(-2, 2));
        await Until(() => view.PickWorker(view.Screen(worker.Pos, 1))?.Id == worker.Id, "the worker appearing where their model can be clicked", 2);
        await Click(view.Screen(worker.Pos, 1));
        Require(view.Selection.Worker == worker.Id, "A left click on a worker must select them.");
        var point = view.Screen(tree.Pos) - new Vector2(0, 70);
        Require(Uncovered(point), "The tree must be clear of the worker's page.");
        var windowPoint = GetViewport().GetFinalTransform() * point;
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Right, ButtonMask = MouseButtonMask.Right, Position = windowPoint, GlobalPosition = windowPoint, Pressed = true });
        await Until(() => view.Gathering, "a right click on a tree starting to gather", 4);
        await ReleaseGather(windowPoint);
        Require(view.Selection.Worker == worker.Id, "A right click on a tree must leave a selected worker marked.");
        Require(panel.HeadingTitle.Text == worker.Name, "A right click on a tree must leave the worker's page open.");
        Hosted.Fire(worker); await CloseWithEsc();
        await WarpAndWait(home);
    }

    /// <summary>One right click walks over to a loose piece and picks it up whole, without the gather animation.</summary>
    private async Task CheckOneRightClickWalksOverAndPicksUpAWholeLoosePiece() {
        var home = Hosted.Player;
        var gatheringPosition = Terrain.Spawn - new Vector2(30, 30);
        // Full-size tree crowns reach several tiles up the screen, so clear enough room for a clean click.
        RemoveThings(Hosted, t => t.Pos.DistanceTo(gatheringPosition) < 12);
        Warp(Hosted, gatheringPosition);
        // Far enough that the player has to keep walking after the button is released.
        var looseOre = Hosted.Add(ThingKind.LooseCoal, gatheringPosition + new Vector2(2, 0), 2);
        int oreBefore = world.Backpack["coal"];
        await Until(() => view.PropOf(looseOre.Id) is { Shown: true }, "the loose ore appearing", 2);
        var point = view.Screen(looseOre.Pos) - new Vector2(0, 12) * view.Zoom;
        Require(view.Pick(point)?.Id == looseOre.Id, "The loose ore fixture must be selectable.");
        var windowPoint = GetViewport().GetFinalTransform() * point;
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Right, ButtonMask = MouseButtonMask.Right, Position = windowPoint, GlobalPosition = windowPoint, Pressed = true });
        await Until(() => Input.IsMouseButtonPressed(MouseButton.Right) && world.Player.DistanceTo(gatheringPosition) > .01f,
            "the right click starting the walk to the loose ore", 2);
        RightRelease(windowPoint);
        bool harvestAnimation = false;
        await Until(() => {
            harvestAnimation |= view.PlayerAnimation == ActorAction.Gather;
            return world.Find(looseOre.Id) == null;
        }, "the loose ore being picked up after the click is released", 5);
        Require(world.Find(looseOre.Id) == null && world.Backpack["coal"] == oreBefore + 2, "One right-click must walk over and pick up the whole loose piece.");
        Require(!harvestAnimation, "Picking up loose ore must not play the gathering animation.");
        await WarpAndWait(home);
    }

    /// <summary>A bush shows fewer berries as it loses them, in five stages, and picking it clean hides only its fruit, which shows again once it is replenished.</summary>
    private async Task CheckBerryBushThinsItsFruitAsItIsPickedAndHidesOnlyTheFruitWhenClean() {
        // Exercise the rendered bush's independent fruit handle through real gathering input.
        var home = Hosted.Player;
        var berryBush = Hosted.Add(ThingKind.Berries, world.Player + new Vector2(1, -1), 4);
        Drop(Hosted, "berries");
        await Until(() => view.PropOf(berryBush.Id) is BushProp { Shown: true }, "the berry bush appearing", 2);
        var bushProp = (BushProp)view.PropOf(berryBush.Id)!;
        Require(bushProp.Fruit is { Visible: true }, "A ripe berry bush must display its fruit.");
        // A full bush holds 24 berries in 16 clusters, and every 6 berries picked take 4 clusters away.
        // Every cluster is drawn with the same triangles, so the shown fruit's share of a full bush's triangles counts its clusters.
        await ShowBushBerries(berryBush, bushProp, 24);
        int fullBush = Triangles(bushProp.Fruit);
        var fullSpread = bushProp.Fruit.Mesh.GetAabb().Size;
        foreach (var (berries, clusters) in new[] { (19, 16), (18, 12), (13, 12), (12, 8), (7, 8), (6, 4), (1, 4) }) {
            await ShowBushBerries(berryBush, bushProp, berries);
            int shown = Triangles(bushProp.Fruit) * 16 / fullBush;
            Require(bushProp.Fruit.Visible && shown == clusters, $"A bush with {berries} berries should show {clusters} berry clusters, not {shown}.");
        }
        await ShowBushBerries(berryBush, bushProp, 4);
        // The berries left are spread all around the bush, not kept to one side.
        var quarterSpread = bushProp.Fruit.Mesh.GetAabb().Size;
        Require(quarterSpread.X > fullSpread.X * .6f && quarterSpread.Z > fullSpread.Z * .6f,
            $"A quarter-full bush's berries should spread across most of the full bush's {fullSpread.X:0.00} by {fullSpread.Z:0.00}, not {quarterSpread.X:0.00} by {quarterSpread.Z:0.00}.");
        var point = view.Screen(berryBush.Pos, .35f);
        Require(view.Pick(point)?.Id == berryBush.Id, "The bush foliage must select its berry resource.");
        await Click(point);
        Require(ShowsResourceStock("berries", "4"), "Inspecting a berry bush must show four berries in its item slot.");
        int soundsBefore = sounds.Played;
        var press = RightPress(berryBush.Pos, .35f);
        await Until(() => sounds.Heard("rustle", soundsBefore), "picking a berry bush by hand rustling its leaves", 3);
        await Until(() => berryBush.Remaining == 0, "holding RMB on a berry bush picking it clean", world.Data.GatherSeconds + 3);
        await ReleaseGather(press);
        Require(berryBush.Remaining == 0, "Harvesting must empty the berry bush.");
        await Until(() => ShowsResourceStock("berries", "0") && HasLabel(panel, "Picked clean"),
            "the picked bush showing a zero count and the regrowth note", 2);
        Require(world.Backpack["berries"] == 4, "Harvesting must put the berries in the backpack.");
        Require(!bushProp.Fruit.Visible, "Harvesting must hide the fruit.");
        Require(bushProp.Body.Visible, "Harvesting must leave the bush body visible.");
        await ShowBushBerries(berryBush, bushProp, 4);
        Require(bushProp.Fruit.Visible, "A replenished bush must show its fruit again.");
        await Until(() => ShowsResourceStock("berries", "4") && !HasLabel(panel, "Picked clean"),
            "the refilled bush showing its berries with no regrowth note", 2);
        await CloseWithEsc();
        RemoveThings(Hosted, t => t == berryBush);
        await WarpAndWait(home);
    }

    private async Task CheckLeavesAreRakedWithACarriedRake() {
        var home = Hosted.Player;
        var start = Terrain.Spawn - new Vector2(30, 30);
        RemoveThings(Hosted, t => t.Pos.DistanceTo(start) < 12);
        Warp(Hosted, start);
        string lantern = GiveLantern(Hosted, 3);
        Hosted.Lanterns.ToggleInHand(Lanterns.Id(lantern));
        var wear = view.PlayerRig.Lanterns!;
        var leaves = Hosted.Add(ThingKind.LeafSpot, start + Vector2.Down * 1.25f, World.LeavesPerSpot);
        int before = Hosted.Backpack["leaves"];
        int acorns = Hosted.Backpack["acorn"];
        await Until(() => view.PropOf(leaves.Id) is { Shown: true }, "the leaf spot appearing in the clearing", 2);
        var point = RightPress(leaves.Pos);
        await Until(() => view.PlayerAnimation == ActorAction.Gather, "gathering leaves by hand", 2);
        Require(view.PlayerRig.ToolShown == null, "Without a rake, the player must gather leaves with empty hands.");
        Require(!wear.Hand.Node.Visible && wear.Worn.Any(lamp => lamp?.Light.IsVisibleInTree() == true),
            "Picking leaves by hand must move the lit lantern to the belt.");
        await ReleaseGather(point);

        Give(Hosted, "rake", 1);
        await Until(() => world.Backpack["rake"] > 0, "the rake reaching the backpack", 2);
        int soundsBefore = sounds.Played;
        point = RightPress(leaves.Pos);
        await Until(() => view.PlayerAnimation == ActorAction.Rake && sounds.Heard("rake_leaves", soundsBefore),
            "a two-handed rake stroke with its leaf rustle", 2);
        Require(view.PlayerRig.ToolShown == "rake", "Gathering leaves with a rake must show it in the player's hands.");
        Require(wear.Hand.Light.IsVisibleInTree(), "Using the rake must keep the lantern in the hand.");
        var teeth = view.PlayerRig.Root.Transform * view.PlayerRig.RakeTines;
        Require(Mathf.Abs(teeth.Y - WorldView.To3(leaves.Pos).Y) < .06f
            && new Vector2(teeth.X, teeth.Z).DistanceTo(leaves.Pos) < .35f,
            $"The rake must brush the leaf spot when it rustles. Teeth at {teeth}, leaf spot at {leaves.Pos}.");
        await Until(() => world.Backpack["leaves"] > before, "raking leaves into the backpack", 3);
        await ReleaseGather(point);

        await WarpAndWait(leaves.Pos);
        soundsBefore = sounds.Played;
        point = RightPress(leaves.Pos);
        await Until(() => sounds.Heard("rake_leaves", soundsBefore), "raking leaves underfoot", 2);
        teeth = view.PlayerRig.Root.Transform * view.PlayerRig.RakeTines;
        Require(Mathf.Abs(teeth.Y - WorldView.To3(leaves.Pos).Y) < .06f
            && new Vector2(teeth.X, teeth.Z).DistanceTo(leaves.Pos) < .48f,
            $"Raking a leaf spot underfoot must brush the near leaves. Teeth at {teeth}, leaf spot at {leaves.Pos}.");
        await ReleaseGather(point);

        RemoveThings(Hosted, t => t == leaves);
        Drop(Hosted, "leaves", Hosted.Backpack["leaves"] - before);
        Drop(Hosted, "acorn", Hosted.Backpack["acorn"] - acorns);
        Drop(Hosted, "rake", 1);
        Hosted.Lanterns.ToggleInHand(Lanterns.Id(lantern));
        Drop(Hosted, lantern, 1);
        await WarpAndWait(home);
    }

    /// <summary>A loose piece far enough behind a tree sits under its crown on screen and is still the one picked; a crown alone picks nothing, and the foot of the trunk picks the tree.</summary>
    private async Task CheckATreeCrownKeepsALoosePieceBehindItClickable() {
        var tree = world.Things.First(t => t.Kind == ThingKind.Tree && t.Pos == Terrain.Spawn + new Vector2(5, 0));
        var hidden = Hosted.Add(ThingKind.LooseCoal, tree.Pos - new Vector2(3.3f, 3.3f), 2);
        await Until(() => view.PropOf(hidden.Id) is { Shown: true }, "the loose piece being drawn under the canopy", 2);
        var point = view.Screen(hidden.Pos, .15f);
        Require(view.Pick(point)?.Id == hidden.Id, "A tree crown must not steal the click from a loose piece behind it.");
        RemoveThings(Hosted, t => t == hidden);
        await Until(() => view.PropOf(hidden.Id) is not { Shown: true }, "the loose piece disappearing", 2);
        Require(view.Pick(point) == null, "A crown alone must not select its tree, so a right-click in a forest can swing.");
        Require(view.Pick(view.Screen(tree.Pos, .5f))?.Id == tree.Id, "Clicking the foot of a trunk must select its tree.");
    }

    /// <summary>A tree felled in front of the player topples over the stump it leaves, and holding the right mouse button on the stump digs it up with the shovel.</summary>
    private async Task CheckFelledTreeTopplesOverItsStumpWhichAShovelDigsUp() {
        // The server's position, since the window's copy may not have caught up with the last check's warp.
        var start = Hosted.Player;
        var tree = Hosted.Add(ThingKind.Tree, start + new Vector2(2, 2), 4);
        Give(Hosted, "steel_shovel", 1);
        await Until(() => view.PropOf(tree.Id) is { Shown: true } && world.Backpack["steel_shovel"] > 0,
            "the tree appearing and the shovel reaching the backpack", 2);
        int wood = world.Backpack["wood"];
        var point = RightPress(tree.Pos);
        await Until(() => world.Find(tree.Id) == null && view.Departing == 1, "holding RMB on a tree felling it, its model toppling once the tree is gone", 8);
        RightRelease(point);
        var stump = world.Things.Single(t => t.Kind == ThingKind.Stump && t.Pos == tree.Pos);
        Require(view.PropOf(stump.Id) is DugProp { Shown: true }, "The stump must stand under the toppling tree.");
        await Until(() => view.Departing == 0, "the felled tree fading away over its stump", 4);
        Require(view.Pick(view.Screen(stump.Pos, .2f))?.Id == stump.Id, "the stump should still pick at its cut face once the fallen trunk comes to rest");
        int soundsBefore = sounds.Played;
        point = RightPress(stump.Pos);
        await Until(() => stump.Progress > 0 && view.PlayerAnimation == ActorAction.Dig && (sounds.Heard("dig_earth", soundsBefore) || sounds.Heard("dig_toss", soundsBefore)), "holding RMB on a stump digging at it with the shovel, heard in the soil", 6);
        await Until(() => world.Find(stump.Id) == null && view.Departing == 1, "the stump coming out of the ground, thrown up as it goes", 8);
        await Until(() => world.Backpack["wood"] == wood + 3 && view.Departing == 0 && view.PlayerAnimation != ActorAction.Dig, "the stump's wood in the backpack, its model gone and the digging done", 3);
        await ReleaseGather(point);
        var log = await CutSmallFallenTrunk(tree.Id);
        var cut = RightPress(log.Pos, .18f);
        await Until(() => world.Find(log.Id) == null && world.Backpack["wood"] == wood + 7, "splitting the Log into four Wood", 8);
        await ReleaseGather(cut);
        await Until(() => view.Departing == 0, "the split Wood's pieces fading away before the next check counts departing models", 3);
        Drop(Hosted, "steel_shovel", 1); Drop(Hosted, "wood", 7);
        await CloseWithEsc(); await WarpAndWait(start);
    }

    /// <summary>A stump a building goes up over just goes, however far it was dug: only one dug out is thrown up out of the ground.</summary>
    private async Task CheckStumpBuiltOverGoesWithoutBeingThrownUp() {
        var at = Hosted.Player + new Vector2(2, 2);
        var stump = Hosted.Add(ThingKind.Stump, at, World.StumpWood); stump.Progress = GatherRules.DigSeconds * .8f;
        await Until(() => view.PropOf(stump.Id) is { Shown: true }, "the stump appearing", 2);
        Require(view.PropOf(stump.Id) is DugProp { Shown: true }, "A stump in sight must be drawn.");
        Give(Hosted, world.Data.Buildings[ThingKind.Chest].Cost);
        var chest = Hosted.Construction.Build(ThingKind.Chest, at);
        await Until(() => world.Find(stump.Id) == null && view.PropOf(stump.Id) is not { Shown: true }, "the built-over stump disappearing", 2);
        Require(chest != null && world.Find(stump.Id) == null, "A chest must go up over a stump and clear it away.");
        Require(view.Departing == 0 && view.PropOf(stump.Id) is not { Shown: true }, "A stump built over must just go, not be thrown up through the building.");
        RemoveThings(Hosted, t => t == chest); Settle();
    }

    /// <summary>An axe's head bites the side of the trunk as the chop is heard, wherever the player stands to fell it.</summary>
    private async Task CheckAnAxeBlowBitesTheTrunksSide() {
        var start = Hosted.Player;
        var (wood, stone) = (world.Backpack["wood"], world.Backpack["stone"]);
        foreach (var offset in new[] { new Vector2(2, 1), new Vector2(-1.6f, 1.9f) }) {
            var (tree, press, end) = await WorkUntilBlowHeard(start, ThingKind.Tree, offset, "chop_tree", rig => rig.Holds(ActorRig.AxeHeadPoint));
            var (seat, radius) = WorldModels.Trunk(tree.Id);
            float gap = new Vector2(end.X, end.Z).DistanceTo(tree.Pos + new Vector2(seat.X, seat.Z)) - radius;
            Require(gap is > -.08f and < .04f, $"An axe's head must bite the side of the trunk {offset} away as the chop is heard, not {gap:0.00} m off it.");
            await ClearWorked(tree, press, wood, stone);
        }
        await CloseWithEsc(); await WarpAndWait(start);
    }

    /// <summary>
    /// A pick's point lands on the face of the rock as the blow is heard, wherever the player stands, also once the rock
    /// has shrunk; a rock mined of its last piece crumbles away.
    /// </summary>
    private async Task CheckAPickBlowLandsOnTheRocksFace() {
        var start = Hosted.Player;
        var (wood, stone) = (world.Backpack["wood"], world.Backpack["stone"]);
        Give(Hosted, "steel_pick", 1);
        foreach (var offset in new[] { new Vector2(2, -1), new Vector2(-2.1f, .4f) }) {
            var (rock, press, end) = await WorkUntilBlowHeard(start, ThingKind.Stone, offset, "mine_ore", rig => rig.Holds(ActorRig.PickPoint));
            float gap = RestingGap(view.PropOf(rock.Id)!, end);
            Require(gap < .04f, $"A pick's point must land on the face of the rock {offset} away, not {gap:0.00} m off it.");
            // Mined down to its last stones, the rock shrinks, and the pick follows its face in.
            // Ten stones, at two a blow, leave the shrunken rock blows enough for its swing to come round.
            rock.Remaining = 10;
            int soundsBefore = sounds.Played;
            await Until(() => sounds.Heard("mine_ore", soundsBefore), $"the player mining a shrunken rock {offset} away and its blow heard", 8);
            gap = RestingGap(view.PropOf(rock.Id)!, view.PlayerRig.Root.Transform * view.PlayerRig.Holds(ActorRig.PickPoint));
            Require(gap < .04f, $"A pick's point must land on the face of the rock {offset} away once it has shrunk, not {gap:0.00} m off it.");
            // Its last piece mined, the rock breaks apart and crumbles away.
            rock.Remaining = 1;
            await Until(() => view.PropOf(rock.Id) is { Crumbled: >= 0, Body.Visible: true }, $"the rock {offset} away mined of its last piece and crumbling", 8);
            RightRelease(press);
            await Until(() => view.PropOf(rock.Id) is { Body.Visible: false }, $"the crumbled rock {offset} away gone", 2);
            await ClearWorked(rock, null, wood, stone);
        }
        Drop(Hosted, "steel_pick", 1);
        await CloseWithEsc(); await WarpAndWait(start);
    }

    /// <summary>A shovel's blade goes into the ground at the foot of the stump as the dig is heard, wherever the player stands.</summary>
    private async Task CheckAShovelBlowDigsInAtTheStumpsFoot() {
        var start = Hosted.Player;
        var (wood, stone) = (world.Backpack["wood"], world.Backpack["stone"]);
        Give(Hosted, "steel_shovel", 1);
        // Both stumps are of one named tree, a spruce 0.12 m to its bark, whatever ids the world has given out before.
        // On a thinner trunk the blade stops within a millimetre of the ground, too near for this check to hold from run to run.
        const int tree = 1018;
        foreach (var offset in new[] { new Vector2(1.5f, 1.5f), new Vector2(-2, -.6f) }) {
            var (stump, press, end) = await WorkUntilBlowHeard(start, ThingKind.Stump, offset, "dig_earth", rig => rig.ShovelTip, tree);
            var (seat, radius) = WorldModels.Trunk(stump.OfTree != 0 ? stump.OfTree : stump.Id);
            float gap = new Vector2(end.X, end.Z).DistanceTo(stump.Pos + new Vector2(seat.X, seat.Z)) - radius;
            Require(gap is > -.02f and < .12f && end.Y < 0, $"A shovel's blade must go into the ground at the foot of the stump {offset} away, not {gap:0.00} m out from it and {end.Y:0.00} m up.");
            await ClearWorked(stump, press, wood, stone);
        }
        Drop(Hosted, "steel_shovel", 1);
        await CloseWithEsc(); await WarpAndWait(start);
    }

    /// <summary>Holding the right mouse button at the shoreline refills the starter bottle.</summary>
    private async Task CheckHoldingRightMouseOnShoreRefillsRetainedBottle() {
        RemoveThings(Hosted, t => t.Kind == ThingKind.Water);
        Hosted.Add(ThingKind.Water, world.Player + Vector2.Right * 20, 9999);
        for (int liters = 1; liters <= Water.Capacity; liters++) DropVessels(Hosted, Water.Empty, Water.Liquid, liters);
        Give(Hosted, "empty_bottle", 1);
        var shore = Terrain.WaterPoint(world.Player);
        await WarpAndWait(shore + (shore - Terrain.Lake).Normalized() * 1.8f);
        var shorePoint = view.Screen(shore, .8f);
        await Hover(shorePoint);
        Require(world.Find(view.Hover)?.Kind == ThingKind.Water, "Pointing at the shoreline should show the water target.");
        await SurvivalReviewShot("water-source");
        await Click(shorePoint);
        Require(ShowsResourceStock("fresh_water", null) && panel.HeadingIcon.Texture == Icons.Of("fresh_water"),
            "The lake must show the water droplet in its heading and unnumbered slot.");
        Require(HasLabel(panel, "Hold RMB to drink or fill a container."), "The lake must show how to collect water.");
        await CloseWithEsc();
        var press = RightPress(shore, .8f);
        await Until(() => Vessels.Count(world.Backpack, Water.Empty, Water.Liquid, 3) == 1 && world.Backpack["empty_bottle"] == 0, "holding right mouse on the shoreline filling the retained bottle", world.Data.GatherSeconds + 3);
        await ReleaseGather(press);

        await KeyStroke(Key.Tab);
        await ShownBagCellOf(Vessels.First(world.Backpack, Water.Empty, Water.Liquid, 3)!);
        await SurvivalReviewShot("filled-bottle"); await CloseWithEsc();
    }
}
