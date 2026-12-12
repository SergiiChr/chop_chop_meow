using System.Threading.Tasks;
using Godot;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>Waits for the player to stop in the window and for the server to receive that position.</summary>
    private async Task UntilStandingStill(string what) {
        // The next movement update handles the released key and begins braking.
        await NextFrame();
        await Until(() => view.PlayerAnimation == ActorAction.Idle && world.Player.DistanceTo(Hosted.Player) < .01f, what, 3);
    }

    /// <summary>Walks to a finished Pier's shore approach and opens its page with a click on the shed.</summary>
    private async Task OpenFinishedPierPage(Thing pier) {
        await WarpAndWait(PierSite.Approach(pier));
        await Until(() => view.PropOf(pier.Id) is { Shown: true }, "the finished Pier appearing", 2);
        await Click(view.Screen(PierSite.ToWorld(pier, PierSite.Shed), PierSite.DeckHeight + 1));
        await Until(() => Named("craft_boat") is Button, "the finished Pier's page showing the Boat recipe", 3);
    }

    /// <summary>Puts one boat's materials in the dry dock from the player's backpack.</summary>
    private void SupplyDryDock(Thing pier) {
        Give(Hosted, Hosted.Data.BoatMaterials);
        foreach (var (item, amount) in Hosted.Data.BoatMaterials)
            Checks.Require(Hosted.Piers.Supply(pier, item, amount) == amount, $"the dry dock must take {amount} {item}");
    }

    /// <summary>Double-clicks the Boat recipe, which walks the player into the shed and starts a hull in the first dock.</summary>
    private async Task StartHullByHand(Thing pier) {
        await DoubleClick(Named("craft_boat")!);
        await Until(() => world.Me.PierShed == pier.Id && world.Find(pier.Id)?.BoatBerth == 1 && Named("exit_building") is Button,
            "double-click walking to the shed and starting the hand-built boat in an empty berth", 8);
    }
}
