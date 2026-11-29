using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task CheckExitBuildingLeavesTheHullInTheDryDock() {
        var home = Hosted.Player;
        var pier = PlaceFinishedPier(Hosted);
        Warp(Hosted, PierSite.Approach(pier));
        Give(Hosted, Hosted.Data.BoatMaterials);
        foreach (var (item, amount) in Hosted.Data.BoatMaterials) Hosted.Piers.Supply(pier, item, amount);
        await Until(() => world.Find(pier.Id)?.BoatBerth == 1, "the dry dock getting its materials", 3);
        await Click(view.Screen(PierSite.ToWorld(pier, PierSite.Shed), PierSite.DeckHeight + 1));
        await Until(() => Named("build_boat") is Button { Disabled: false }, "the Pier page showing Build boat", 3);
        await Click(Named("build_boat")!);
        await Until(() => world.Me.PierShed == pier.Id && Named("exit_building") is Button, "walking to and entering the shed", 8);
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
