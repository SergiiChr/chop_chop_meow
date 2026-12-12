using System.Threading.Tasks;
using Godot;
using static Checks;

namespace ChopChopMeow;

public partial class Game {

    /// <summary>The intro film covers the start menu and takes every click and key until Esc skips it and nothing else.</summary>
    private async Task CheckIntroFilmCoversTheStartMenuUntilEsc() {
        ShowStart();
        // The film plays when the game opens, which a check run does without: no input starts it.
        PlayIntro();
        await Until(() => intro is { Visible: true }, "the intro film covering the start menu", 3);
        await Click(FindButton(startMenu.Screen, "Options")!);
        Require(intro!.Visible && FindButton(startMenu.Screen, "New game") != null, "A click must not reach the start menu under the intro film.");
        await KeyStroke(Key.Escape);
        Require(!IsInstanceValid(intro), "Esc must skip the intro film and take it off the screen.");
        Require(startMenu.Visible && FindButton(startMenu.Screen, "New game") != null, "Skipping the intro film must leave the start menu as it was.");
        await Click(FindButton(startMenu.Screen, "Options")!);
        Require(FindButton(startMenu.Screen, "New game") == null, "The start menu must take clicks again once the intro film is gone.");
        await KeyStroke(Key.Escape);
    }
}
