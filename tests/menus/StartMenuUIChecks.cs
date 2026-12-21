using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunStartGameUIChecks() {
        await TestClean(CheckEmptySaveSlotsAreDisabled);
        await TestClean(CheckNewGameOpensDirectlyInTheClearing);
    }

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

    private async Task CheckEmptySaveSlotsAreDisabled() {
        await Click(FindButton(startMenu.Screen, "Load game")!);
        Require(Enumerable.Range(0, Saves.SlotCount + 1).All(n => FindButton(startMenu.Screen, $"{Saves.SlotName(n)} · empty")!.Disabled), "Empty save slots must not be loadable.");
        await Click(FindButton(startMenu.Screen, "Back · Esc")!);
    }

    private async Task CheckNewGameOpensDirectlyInTheClearing() {
        await Click(FindButton(startMenu.Screen, "New game")!);
        Require(!startMenu.Visible && !view.Paused, "New game must close the start menu and resume the world.");
        Require(!panel.Visible && !bag.Visible, "New game must open in the clearing with the side panel and backpack closed.");
    }
}
