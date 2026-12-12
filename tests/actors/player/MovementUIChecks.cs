using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {

    /// <summary>WASD jogs and Shift while moving sprints, unless the player is too thirsty.</summary>
    private async Task CheckWasdJogsAndShiftSprintsUnlessTooThirsty() {
        var home = Hosted.Player;
        var start = world.Player;
        int soundsBefore = sounds.Played;
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.D, Keycode = Key.D, Pressed = true });
        await Until(() => view.PlayerAnimation == ActorAction.Jog && world.Player.DistanceTo(start) > .25f && sounds.Heard("footsteps_default", soundsBefore),
            "WASD moving the player through Godot input with the full jogging cycle and grass footsteps", 2);
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.D, Keycode = Key.D, Pressed = false });
        await Until(() => !Input.IsPhysicalKeyPressed(Key.D), "the jog key release reaching the game", 2);
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Shift, Keycode = Key.Shift, Pressed = true });
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.A, Keycode = Key.A, Pressed = true });
        await Until(() => world.Me.Sprinting && view.PlayerAnimation == ActorAction.Run, "Shift while moving sprinting with the running cycle", 2);
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.A, Keycode = Key.A, Pressed = false });
        await Until(() => !world.Me.Sprinting, "the sprint ending after the movement key is released", 2);
        Require(!world.Me.Sprinting, "Shift alone must not sprint once the player stops.");
        float drink = world.Thirst; SetNeeds(Hosted, thirst: 10); Settle();
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.A, Keycode = Key.A, Pressed = true });
        await Until(() => Input.IsPhysicalKeyPressed(Key.A) && view.PlayerAnimation == ActorAction.Jog, "the thirsty player jogging", 2);
        Require(!world.Me.Sprinting && view.PlayerAnimation == ActorAction.Jog, "Under 15% drink the player must be too weak to sprint.");
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.A, Keycode = Key.A, Pressed = false });
        SetNeeds(Hosted, thirst: drink);
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Shift, Keycode = Key.Shift, Pressed = false });
        await WarpAndWait(home);
    }
}
