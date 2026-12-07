using System;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>The UI checks of the Pier: marking and building it, its dry dock and docks, and walking over its lip.</summary>
    private async Task RunPierUIChecks() {
        await TestClean(CheckMarkedPierShowsDeliveriesAndWorkerConstruction);
        await TestClean(CheckWorkersProduceBoatsAndTheCardRefusesWithoutSupplies);
        await TestClean(CheckExitBuildingLeavesTheHullInTheDryDock);
        await TestClean(CheckADockedBoatBoardsFromThePierPage);
        await TestClean(CheckTheLastPushWalksTheBuilderOutOntoTheDeck);
        await TestClean(CheckFirstPersonKeepsItsHeadingAcrossThePierLip);
    }

    /// <summary>Checks the camera and the visible body while each real movement key carries the player across the lip.</summary>
    private async Task CheckFirstPersonKeepsItsHeadingAcrossThePierLip() {
        var home = Hosted.Player;
        var pier = PlaceFinishedPier(Hosted);
        var normal = PierSite.Seaward(pier);
        var lip = pier.ToWorld(new Vector2(.05f, PierSite.MainDeck.Position.Y));
        await ToggleFirstPersonPreviewInPauseMenu();
        var camera = GetViewport().GetCamera3D();
        var original = view.FirstPersonForward;
        foreach (var (key, up, turn) in new[] {
            (Key.W, true, 0f), (Key.S, false, 0f), (Key.A, true, Mathf.Pi / 2), (Key.D, false, Mathf.Pi / 2)
        }) {
            var heading = normal.Rotated(turn);
            var travel = up ? normal : -normal;
            var start = lip - travel * 1.35f;
            Warp(Hosted, start);
            LookAlong(heading);
            await Until(() => world.Player.DistanceTo(start) < .03f && view.FirstPersonForward.Dot(heading) > .999f,
                $"facing the Pier for the {key} crossing", 3);
            int crossingFrames = 0;
            await Holding(key, () => Until(() => {
                var root = view.PlayerRig.Root.GlobalTransform;
                float past = (new Vector2(root.Origin.X, root.Origin.Z) - lip).Dot(travel);
                if (Mathf.Abs(past) < .35f) {
                    var eyes = -camera.GlobalBasis.Z;
                    var chest = root.Basis.Z;
                    Require(new Vector2(eyes.X, eyes.Z).Normalized().Dot(heading) > .995f &&
                        new Vector2(chest.X, chest.Z).Normalized().Dot(heading) > .995f,
                        $"pressing {key} across the Pier lip must keep the camera and the body facing the same direction");
                    crossingFrames++;
                }
                return past > 1.1f;
            }, $"crossing the Pier lip with {key}", 5));
            Require(crossingFrames >= 3, $"the {key} crossing must show the walker going over the lip");
            // A step the window sent before the key came up still reaches the server, so the next warp waits for it.
            await UntilStandingStill($"the walker stopping after the {key} crossing");
        }
        LookAlong(original);
        await Frames();
        await ToggleFirstPersonPreviewInPauseMenu();
        RemoveThings(Hosted, t => t == pier);
        Warp(Hosted, home);
        await Frames();
    }

    /// <summary>Waits until the player stands in the same spot for five frames, on the server and in the window alike.</summary>
    private async Task UntilStandingStill(string what) {
        var (last, server) = (world.Player, Hosted.Player);
        int still = 0;
        await Until(() => {
            still = world.Player == last && Hosted.Player == server && world.Player.DistanceTo(server) < .01f ? still + 1 : 0;
            (last, server) = (world.Player, Hosted.Player);
            return still >= 5;
        }, what, 3);
    }

    private async Task CheckMarkedPierShowsDeliveriesAndWorkerConstruction() {
        var home = Hosted.Player;
        var pier = PierSteps.MarkPier(Hosted);
        Warp(Hosted, PierSite.Approach(pier));
        await ClickOn(pier);
        await Until(() => HasLabel(panel, "1 / 2 · Deliver materials") && ShowsChild(panel, "supply_planks") && ShowsChild(panel, "supply_stone_brick"),
            "opening the marked Pier directly on its two delivery slots", 3);
        foreach (var (item, amount) in Hosted.Data.PierMaterials) {
            Give(Hosted, item, amount);
            Hosted.Piers.Supply(pier, item, amount);
        }
        await Until(() => HasLabel(panel, "2 / 2 · Build the Pier") && HasLabel(panel, "1 working day")
            && OnPage("progress") is ProgressBar { Value: 0 }, "the supplied Pier page offering hammer work", 3);
        var builder = AddWorker(Hosted, PierSite.Approach(pier));
        builder.Tool = "wood_hammer";
        Hosted.SetDuty(builder, pier, JobKind.Build, true);
        await Until(() => pier.Progress > 0 && view.WorkerAnimation(builder.Id) == ActorAction.Hammer,
            "the worker swinging a hammer while building the Pier", 5);
        builder.Tool = "";
        Hosted.Fire(builder);
        Give(Hosted, "wood_hammer", 1);
        pier.Progress = Hosted.Piers.StageSeconds - 1.3f;
        var deck = pier.ToWorld(new Vector2(0, 4));
        await Until(() => view.Pick(view.Screen(deck, PierSite.DeckHeight))?.Id == pier.Id, "the partly built deck accepting a hammer click", 3);
        var press = RightPress(deck, PierSite.DeckHeight);
        await Until(() => view.PlayerAnimation == ActorAction.Hammer, "the player swinging their own hammer on the Pier", 3);
        await Until(() => pier.PierStage == PierStage.Open, "the player finishing Pier construction by holding right mouse", 5);
        RightRelease(press);
        await OpenWorkers();
        await Until(() => Named("job_build") is Button job && HasLabel(job, "Build boats"),
            "a finished Pier offering workers Build boats", 3);
        Drop(Hosted, "wood_hammer", 1);
        RemoveThings(Hosted, t => t == pier);
        Warp(Hosted, home);
        await CloseWithEsc();
    }

    /// <summary>The Worker assignment window sets the Pier producing boats, which puts the hard hat on the Boat card, and the card refuses to start a hull without supplies.</summary>
    private async Task CheckWorkersProduceBoatsAndTheCardRefusesWithoutSupplies() {
        var home = Hosted.Player;
        var pier = PlaceFinishedPier(Hosted);
        await OpenFinishedPierPage(pier);
        Require(!ShowsChild(panel, "kept"), "A new Pier's Boat recipe should show no worker hat.");
        var card = Named("craft_boat")!;
        var cardBox = card.GetGlobalRect();
        var textBox = ((Control)card.FindChild("recipe_text", true, false)!).GetGlobalRect();
        float top = textBox.Position.Y - cardBox.Position.Y, bottom = cardBox.End.Y - textBox.End.Y;
        Require(top > 4 && bottom > 4 && Mathf.Abs(top - bottom) <= 2,
            $"The Boat name and ingredients should sit centered inside the recipe card, not {top:0.0} px and {bottom:0.0} px from its edges.");
        Require(HasLabel(panel, "0.04 working days") && panel.FindChild("progress", true, false) is ProgressBar { Value: 0 }
            && ShowsChild(panel, "supply_planks") && ShowsChild(panel, "supply_steel_parts"),
            "The idle dry dock should show its empty process bar beside the input slots.");
        Require(HasLabel(panel, "Docks") && Named("berth_1") is ItemSlot { Disabled: true, Icon: not null, TooltipText: "Dock 1 · Empty" },
            "The empty dock should show an outlined boat with an empty-dock tooltip.");
        await OpenWorkers();
        await ChooseProducing("Boat");
        await Until(() => pier.BoatMarked && ShowsChild(panel, "kept"), "producing boats showing the worker hat on the Boat card", 3);
        await ChooseProducing("Nothing");
        await Until(() => !pier.BoatMarked && !ShowsChild(panel, "kept"), "producing Nothing taking the worker hat off", 3);
        await DoubleClick(Named("craft_boat")!);
        await Until(() => messages.Shown.Contains("Bring materials to the dry dock first."), "double-click without supplies reporting the Build refusal", 3);
        Require(!pier.BoatMarked && pier.BoatBerth == 0, "A refused double-click must not change the worker mark or claim a dock.");
        RemoveThings(Hosted, t => t == pier);
        Warp(Hosted, home);
        await CloseWithEsc();
    }

    /// <summary>Building a hull by hand keeps the player in the shed, and Exit building leaves the hull and its dock reserved.</summary>
    private async Task CheckExitBuildingLeavesTheHullInTheDryDock() {
        var home = Hosted.Player;
        var pier = PlaceFinishedPier(Hosted);
        await OpenFinishedPierPage(pier);
        SupplyDryDock(pier);
        await Until(() => Named("build_boat") is Button { Disabled: false, Text: "Build boat" }, "the dry dock offering Build boat", 3);
        Require(pier.BoatBerth == 0 && pier.Inventory.Short(Hosted.Data.BoatMaterials) == null,
            "With the hat off, the dry dock should keep its materials until a player starts a boat.");
        await StartHullByHand(pier);
        Require(!pier.BoatMarked, "Double-clicking to build one boat should leave automatic boatbuilding off.");
        var stood = world.Player;
        await KeyStroke(Key.W);
        Require(world.Player == stood, "W must not walk while building a boat");
        await Until(() => pier.BoatProgress > 0 && panel.FindChild("progress", true, false) is ProgressBar { Value: > 0 and < .3334 },
            "the shared dry-dock progress bar filling as the builder fits the keel", 2);
        float done = pier.BoatProgress;
        await Click(Named("exit_building")!);
        await Until(() => world.Me.PierShed == 0 && world.Player.DistanceTo(PierSite.Door(pier)) < .07f, "Exit building walking the player out of the shed", 3);
        Require(pier.BoatBuilder == 0 && pier.BoatProgress >= done, "leaving the shed must preserve the unfinished hull");
        pier.BoatStage = BoatStage.Planking;
        pier.BoatProgress = .5f;
        await Until(() => panel.FindChild("progress", true, false) is ProgressBar { Value: > .54 and < .57 },
            "the dry-dock bar counting the whole keel and half the planking", 2);
        pier.BoatStage = BoatStage.Launch;
        await Until(() => panel.FindChild("progress", true, false) is ProgressBar { Value: > .87 and < .90 },
            "the dry-dock bar counting the whole keel and planking and half the launch", 2);
        Require(Named("berth_1") is ItemSlot { Disabled: true } reserved && reserved.Icon == Icons.Of("line_boat")
            && reserved.TooltipText.Contains("Reserved"), "The claimed dock should remain outlined and explain its reservation.");
        RemoveThings(Hosted, t => t == pier);
        Warp(Hosted, home);
        await CloseWithEsc();
    }

    /// <summary>A launched boat shows as arriving under Docks, then as a filled icon that boards the boat with a click.</summary>
    private async Task CheckADockedBoatBoardsFromThePierPage() {
        var home = Hosted.Player;
        var pier = PlaceFinishedPier(Hosted);
        await OpenFinishedPierPage(pier);
        var boat = Hosted.Boats.Launch(pier, 2);
        await Until(() => Named("berth_3") is ItemSlot { Disabled: true, TooltipText: "Dock 3 · Boat arriving" } arriving
            && arriving.Icon == Icons.Of("line_boat"), "the far dock showing an outline while its boat is arriving", 3);
        Hosted.Boats.Tick(45);
        await Until(() => Named("berth_3") is ItemSlot { Disabled: false } dock && dock.Icon == Icons.Of("boat")
            && dock.TooltipText.Contains("Click to board"), "the far dock showing a filled boat ready to board", 3);
        await Click(Named("berth_3")!);
        await Until(() => world.Me.BoatId == boat.Id && FindButton(panel, "Get off") != null,
            "walking along the dock to board from the Pier page", 12);
        await Click(FindButton(panel, "Get off")!);
        await Until(() => world.Me.BoatId == 0 && world.Piers.Walkable(world.Player), "getting off onto the dock", 3);
        RemoveThings(Hosted, t => t == pier || t == boat);
        Warp(Hosted, home);
        await CloseWithEsc();
    }

    /// <summary>The builder's last push keeps the camera where they entered the shed and walks them out onto the open deck.</summary>
    private async Task CheckTheLastPushWalksTheBuilderOutOntoTheDeck() {
        var home = Hosted.Player;
        var pier = PlaceFinishedPier(Hosted);
        await OpenFinishedPierPage(pier);
        SupplyDryDock(pier);
        Warp(Hosted, PierSite.Door(pier));
        await Frames();
        var shorePoint = pier.ToWorld(PierSite.Shed);
        var beforeWork = view.Screen(shorePoint, PierSite.DeckHeight);
        await StartHullByHand(pier);
        pier.BoatStage = BoatStage.Launch;
        pier.BoatProgress = .5f;
        await Until(() => pier.BoatProgress > .57f, "pushing the boat from inside the shed", 3);
        Require(view.Screen(shorePoint, PierSite.DeckHeight).DistanceTo(beforeWork) < 1, "entering the shed and pushing the hull must keep the player's camera in place");
        await Until(() => world.Piers.WalkingOut(world.Me) && view.PlayerAnimation == ActorAction.Walk &&
            view.RigOf(world.Me.Id)!.Root.IsVisibleInTree(), "the player visibly walking out behind the released boat", 5);
        await Until(() => world.Me.PierShed == 0 && world.Player.DistanceTo(pier.ToWorld(new(-.2f, 3.55f))) < .1f,
            "the builder standing on the open decking beside the shed", 3);
        RemoveThings(Hosted, t => t == pier || t.Boat?.PierId == pier.Id);
        Warp(Hosted, home);
        await CloseWithEsc();
    }
}
