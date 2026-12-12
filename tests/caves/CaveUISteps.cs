using System;
using System.Threading.Tasks;
using Godot;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>The player holds a key down until something has come of it, then lets go.</summary>
    private async Task HoldKeyUntil(Key key, Func<bool> done, string what) {
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = true });
        try { await Until(done, what, 3); } finally { Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = false }); }
        await Until(() => !Input.IsPhysicalKeyPressed(key), "the movement key released", 2);
    }
}
