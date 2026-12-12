using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {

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
        Hosted.Die(); await Until(() => world.Dead && deathLabel.Text.StartsWith("Respawning in"), "a wolf kill showing only the respawn countdown", 2);
        Hosted.Tick(world.RespawnIn); await Until(() => !world.Dead && deathLabel.Text == "", "the countdown clearing once the player respawns", 2);
        RunUntilMorning(Hosted); SetNeeds(Hosted, health: 100);
        Hosted.Die(); await Until(() => world.Dead && deathLabel.Text.StartsWith("You collapsed\nRespawning in"), "a collapse showing its cause over the respawn countdown", 2);
        Hosted.Tick(world.RespawnIn); await Until(() => !world.Dead && deathLabel.Text == "", "the countdown clearing once the player respawns again", 2);
        // Dying left what the player carried in a box where they fell.
        RemoveThings(Hosted, t => t.Kind == ThingKind.Grave); await CloseWithEsc();
        await WarpAndWait(home);
    }
}
