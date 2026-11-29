using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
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
        await Until(() => HasLabel(panel, "2 / 2 · Build the Pier"), "the supplied Pier page offering hammer work", 3);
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
        Drop(Hosted, "wood_hammer", 1);
        RemoveThings(Hosted, t => t == pier);
        Warp(Hosted, home);
        await CloseWithEsc();
    }

    private async Task CheckExitBuildingLeavesTheHullInTheDryDock() {
        var home = Hosted.Player;
        var pier = PlaceFinishedPier(Hosted);
        Warp(Hosted, PierSite.Approach(pier));
        await Frames();
        await Click(view.Screen(PierSite.ToWorld(pier, PierSite.Shed), PierSite.DeckHeight + 1));
        await Until(() => Named("craft_boat") is Button && !ShowsChild(panel, "kept"),
            "the Pier page showing the Boat recipe with no worker hat", 3);
        await Click(Named("craft_boat")!);
        await Until(() => pier.BoatMarked && ShowsChild(panel, "kept"), "marking the Boat recipe and showing its worker hat", 3);
        await Click(Named("craft_boat")!);
        await Until(() => !pier.BoatMarked && !ShowsChild(panel, "kept"), "clearing the worker hat with a second click", 3);
        Give(Hosted, Hosted.Data.BoatMaterials);
        foreach (var (item, amount) in Hosted.Data.BoatMaterials) Hosted.Piers.Supply(pier, item, amount);
        await Until(() => Named("build_boat") is Button { Disabled: false }, "the supplied Pier offering manual Build boat", 3);
        Require(pier.BoatBerth == 0 && pier.Inventory.Short(Hosted.Data.BoatMaterials) == null,
            "With the hat off, the dry dock should keep its materials until Build boat is pressed.");
        await Click(Named("build_boat")!);
        await Until(() => world.Me.PierShed == pier.Id && world.Find(pier.Id)?.BoatBerth == 1 && Named("exit_building") is Button,
            "walking to the shed and starting the hand-built boat in an empty berth", 8);
        var stood = world.Player;
        await KeyStroke(Key.W);
        Require(world.Player == stood, "W must not walk while building a boat");
        await Until(() => pier.BoatProgress > 0, "the builder fitting the hull", 2);
        float done = pier.BoatProgress;
        await Click(Named("exit_building")!);
        await Until(() => world.Me.PierShed == 0 && world.Player.DistanceTo(PierSite.Door(pier)) < .07f, "Exit building walking the player out of the shed", 3);
        Require(pier.BoatBuilder == 0 && pier.BoatProgress >= done, "leaving the shed must preserve the unfinished hull");
        var boat = Hosted.Boats.Launch(pier, 2);
        await Until(() => Named("berth_3") is Button { Disabled: false }, "the far berth showing its boat", 3);
        await Click(Named("berth_3")!);
        await Until(() => world.Me.BoatId == boat.Id && FindButton(panel, "Get off") != null,
            "walking along the dock to board from the Pier page", 12);
        await Click(FindButton(panel, "Get off")!);
        await Until(() => world.Me.BoatId == 0 && world.Piers.Walkable(world.Player), "getting off onto the dock", 3);
        RemoveThings(Hosted, t => t == pier || t == boat);
        Warp(Hosted, home);
        await CloseWithEsc();
    }
}
