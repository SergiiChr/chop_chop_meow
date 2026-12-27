using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunDeathUIChecks() {
        await TestClean(CheckPinnedPlayerStaysDownAndDeathCountsDown);
        await TestClean(CheckSkipToMorningOnlyForDownedPlayerWithoutCabin);
    }

    /// <summary>A mauled player cannot move; death shows the respawn countdown and respawning clears it.</summary>
    private async Task CheckPinnedPlayerStaysDownAndDeathCountsDown() {
        var home = Hosted.Player;
        RunUntilNight(Hosted); SetMauled(Hosted, true);
        // The pin lasts only while a wolf holds it.
        PlaceWolf(Hosted, new Wolf { Pos = world.Player + Vector2.Right * .8f, Feeding = true, Pinning = true });
        await Until(() => world.Mauled && view.PlayerAnimation == ActorAction.FallBack, "the wolf pin reaching the window and starting the fall", 3);
        var pinnedAt = world.Player;
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.D, Keycode = Key.D, Pressed = true });
        await Seconds(.25);
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.D, Keycode = Key.D, Pressed = false });
        await Frames();
        Require(world.Player == pinnedAt, "A pinned player must not move.");
        await Until(() => view.PlayerAnimation == ActorAction.Mauled, "the pinned player's struggle after falling", 3);
        Require(deathLabel.Text == "", "A pinned player must leave the message to the pinned notice.");
        Hosted.Deaths.Die(); await Until(() => world.Dead && deathLabel.Text.StartsWith("Respawning in"), "a wolf kill showing only the respawn countdown", 2);
        Hosted.Tick(world.RespawnIn); await Until(() => !world.Dead && deathLabel.Text == "", "the countdown clearing once the player respawns", 2);
        RunUntilMorning(Hosted); SetNeeds(Hosted, health: 100);
        Hosted.Deaths.Die(); await Until(() => world.Dead && deathLabel.Text.StartsWith("You collapsed\nRespawning in"), "a collapse showing its cause over the respawn countdown", 2);
        Hosted.Tick(world.RespawnIn); await Until(() => !world.Dead && deathLabel.Text == "", "the countdown clearing once the player respawns again", 2);
        // Dying left what the player carried in a box where they fell.
        RemoveThings(Hosted, t => t.Kind == ThingKind.Grave); await CloseWithEsc();
        await WarpAndWait(home);
    }

    /// <summary>A downed player without a cabin may choose dawn; any cabin restores normal respawning.</summary>
    private async Task CheckSkipToMorningOnlyForDownedPlayerWithoutCabin() {
        // Skipping moves the world on to dawn, which nothing undoes: a load puts the game back as it was.
        Saves.Write(Hosted, UndoSlot);
        try {
            await CloseWithEsc();
            RemoveThings(Hosted, t => t.Kind == ThingKind.Hut);
            RunUntilPhase(Hosted, .9f);
            Hosted.Deaths.Die();
            await Until(() => recovery.Visible, "a downed player's Skip to morning prompt", 2);
            Require(recovery.Visible && recovery.FindChild("skip_morning", true, false) is Button { Disabled: false }, "A downed player without a cabin must see an enabled Skip to morning prompt.");
            await Until(() => Mathf.IsEqualApprox(recovery.Size.Y, recovery.GetCombinedMinimumSize().Y), "the prompt fitting its contents without extra space below the buttons", 2);
            await SurvivalReviewShot("recovery-prompt");
            float previousDay = world.Day;
            await Click((Control)recovery.FindChild("skip_morning", true, false));
            Require(world.RespawnIn == 0, "Skipping morning must complete respawn.");
            Require(world.Day > previousDay, "Skipping morning must advance the world to the next day.");
            Require(world.Time % world.Data.DaySeconds < world.Data.DaySeconds * .1f,
                "Skipping morning must stop at dawn.");
            Hosted.Deaths.Die();
            await Until(() => recovery.Visible, "a player downed again still without a cabin being offered Skip to morning", 2);
            Hosted.Add(ThingKind.Hut, world.Player + Vector2.Right);
            await Until(() => !recovery.Visible, "a new cabin taking Skip to morning away from a downed player", 2);
            Require(world.RespawnIn > 0, "Skip to morning must go because of the cabin, with the player still down.");
        } finally {
            LoadSlot(UndoSlot);
            await StartedGame();
            await CloseWithEsc();
        }
    }
}
