using System;
using System.Threading.Tasks;
using Godot;
using static Checks;

namespace ChopChopMeow;

public partial class Game {
    private async Task CheckCaveSteeringAndWheelZoom() {
        var home = world.Player;
        var inward = ValleyCaves.Inward;
        var start = new CaveLocation(ValleyCaves.EntryPassage, 1.5f);
        try {
            CaveValleySteps.Warp(Hosted, start);
            Hosted.FaceCave(inward);
            await Until(() => world.CaveLocation == start && world.CaveHeading.Dot(inward) > .999f, "the player inside X1", 5);
            var before = world.Player;
            float zoom = caveView.Zoom, surfaceZoom = view.Zoom;
            var center = GetViewport().GetVisibleRect().GetCenter();
            await Wheel(center, MouseButton.WheelUp);
            Require(caveView.Zoom > zoom && view.Zoom == surfaceZoom, "the wheel should zoom the cave view on its own");
            await Wheel(center, MouseButton.WheelDown);
            Require(Mathf.IsEqualApprox(caveView.Zoom, zoom), "the wheel should also zoom back out");
            await HoldCaveControl(Key.A, () => inward.Cross(world.CaveHeading) < -.15f, "A turning left");
            Require(world.Player.DistanceTo(before) < .001f, "turning alone must not translate the player");
            await HoldCaveControl(Key.D, () => inward.Cross(world.CaveHeading) > .05f, "D turning right");
            Require(Mathf.IsEqualApprox(caveView.Zoom, zoom), "turning should leave the zoom unchanged");
            // Let the turn ease to a stop before measuring forward and backward movement.
            await Seconds(.25);
            var facing = world.CaveHeading;
            await HoldCaveControl(Key.W, () => (world.Player - before).Dot(facing) > .12f, "W moving forward");
            var walked = world.Player;
            await HoldCaveControl(Key.S, () => (world.Player - walked).Dot(facing) < -.12f, "S moving backward");
            Require(world.CaveHeading.Dot(facing) > .999f, "backing up should not turn the player around");
        } finally { CaveValleySteps.Warp(Hosted, null, home); }
        await Until(() => world.CaveLocation == null, "the player back on the surface", 5);
    }

    private async Task HoldCaveControl(Key key, Func<bool> done, string what) {
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = true });
        try { await Until(done, what, 3); } finally { Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = false }); }
        await Frames();
    }
}
