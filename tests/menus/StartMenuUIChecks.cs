using System.Threading.Tasks;
using Godot;
using static Checks;

namespace ChopChopMeow;

public partial class Game {

    /// <summary>Launch opens the start menu with no save to continue, and Esc does not leave it.</summary>
    private async Task CheckLaunchOpensTheStartMenuWithNoSaveToContinue() {
        await Until(() => !view.Warming && view.Paused, "the model warm-up finishing and the launch screen holding the world", 3);
        Require(!view.Warming, "The models drawn while loading must be gone by the time the start menu is up.");
        Require(startMenu.Visible, "Launch must show the start menu.");
        Require(view.Paused, "Launch must hold the world.");
        Require(FindButton(startMenu.Screen, "New game") != null, "Launch must offer a new game.");
        Require(FindButton(startMenu.Screen, "Continue")!.Disabled, "Launch must offer no save to continue.");
        float launchTime = world.Time; await KeyStroke(Key.Escape);
        Require(startMenu.Visible && world.Time == launchTime, "Esc must not leave the start menu, and the world must not advance behind it.");
    }
}
