using System.Threading.Tasks;
using Godot;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>A bracket tap whose first visible frame can be checked before the turn settles.</summary>
    private static void TapCameraTurn(Key key) {
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Pressed = true });
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Pressed = false });
    }

    /// <summary>Holds W for the next drawn frame, then releases it before the camera can advance again.</summary>
    private async Task WalkOneFrameWhileTurning() {
        await Holding(Key.W, async () => { Input.FlushBufferedEvents(); await Frames(1); });
        Input.FlushBufferedEvents();
    }

    /// <summary>Clicks the current displayed frame, before the camera moves its target to another screen point.</summary>
    private void TapCameraTarget(Vector2 point) {
        var at = GetViewport().GetFinalTransform() * point;
        Input.ParseInputEvent(new InputEventMouseButton {
            ButtonIndex = MouseButton.Left,
            ButtonMask = MouseButtonMask.Left,
            Position = at,
            GlobalPosition = at,
            Pressed = true
        });
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Position = at, GlobalPosition = at });
        Input.FlushBufferedEvents();
    }

    /// <summary>Waits for the visible camera heading, not for a fixed animation time.</summary>
    private Task WaitForCameraTurn(Vector3 heading, string what) {
        var camera = GetViewport().GetCamera3D();
        return Until(() => camera.GlobalBasis.Z.IsEqualApprox(heading), what, 2);
    }
}
