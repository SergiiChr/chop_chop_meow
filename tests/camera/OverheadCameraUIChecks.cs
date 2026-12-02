using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunOverheadCameraUIChecks() {
        await TestClean(CheckBracketKeysTurnTheOverheadCameraAroundThePlayer);
        await TestClean(CheckWalkingAndPickingFollowTheTurnedView);
        await TestClean(CheckBracketsDoNotTurnTheFirstPersonCamera);
        await Test(CheckCanopyFadingFollowsTheTurnedView);
    }

    private async Task CheckBracketKeysTurnTheOverheadCameraAroundThePlayer() {
        var camera = GetViewport().GetCamera3D();
        var home = world.Player;
        var start = camera.GlobalBasis.Z;
        var centre = view.Screen(home);
        await Wheel(centre, MouseButton.WheelUp);
        float size = camera.Size;

        await KeyStroke(Key.Bracketleft);
        var left = camera.GlobalBasis.Z;
        Require(left.X < -.6f && left.Z > .6f, "The left bracket must turn the overhead camera a quarter turn.");
        Require(Mathf.IsEqualApprox(left.Y, start.Y), "Turning must leave the camera pitch unchanged.");
        Require(Mathf.IsEqualApprox(camera.Size, size) && view.Screen(home).DistanceTo(centre) < .1f,
            "Turning must keep the player in place on screen at the same zoom.");

        await KeyStroke(Key.Bracketright);
        Require(camera.GlobalBasis.Z.IsEqualApprox(start), "The right bracket must undo the left bracket's turn.");
        await KeyStroke(Key.Bracketright);
        var right = camera.GlobalBasis.Z;
        Require(right.X > .6f && right.Z < -.6f, "The right bracket must turn a quarter turn the other way.");
        for (int i = 0; i < 3; i++) await KeyStroke(Key.Bracketright);
        Require(camera.GlobalBasis.Z.IsEqualApprox(start), "Four turns must bring the camera back to its starting view.");
        await Wheel(centre);
    }

    private async Task CheckWalkingAndPickingFollowTheTurnedView() {
        var home = world.Player;
        var chest = Hosted.Add(ThingKind.Chest, home + new Vector2(-2, -1));
        await Frames();
        await KeyStroke(Key.Bracketright);
        await HoldKeyUntil(Key.W, () => world.Player.DistanceTo(home) > .25f, "walking up after turning the camera");
        var walk = view.Screen(world.Player) - view.Screen(home);
        Require(walk.Y < 0 && Mathf.Abs(walk.X) < 1, "W must still walk straight up the screen after turning.");

        await Click(view.Screen(chest.Pos, .25f));
        Require(Shows(chest), "A click on a chest in the turned view must open its page.");
        await CloseWithEsc();
        await KeyStroke(Key.Bracketleft);
        RemoveThings(Hosted, t => t == chest);
        Warp(Hosted, home);
        await Frames();
    }

    private async Task CheckBracketsDoNotTurnTheFirstPersonCamera() {
        var camera = GetViewport().GetCamera3D();
        await KeyStroke(Key.Bracketleft);
        var overhead = camera.GlobalBasis.Z;
        await ToggleFirstPersonPreviewInPauseMenu();
        var firstPerson = camera.GlobalBasis.Z;
        await KeyStroke(Key.Bracketright);
        Require(camera.GlobalBasis.Z.IsEqualApprox(firstPerson), "Bracket keys must not turn the first-person view.");
        await ToggleFirstPersonPreviewInPauseMenu();
        Require(camera.GlobalBasis.Z.IsEqualApprox(overhead), "Returning overhead must restore the chosen camera angle.");
        await KeyStroke(Key.Bracketright);
    }

    private async Task CheckCanopyFadingFollowsTheTurnedView() {
        var furnace = new Thing { Kind = ThingKind.Reinforced, Pos = world.Player };
        var tree = new Thing { Kind = ThingKind.Tree, Pos = world.Player - Vector2.One };
        await KeyStroke(Key.Bracketright);
        await KeyStroke(Key.Bracketright);
        Require(view.TreeCanopyCoversThing(tree, furnace), "The canopy now in front of the furnace must fade.");
        tree.Pos = world.Player + Vector2.One;
        Require(!view.TreeCanopyCoversThing(tree, furnace), "The canopy now behind the furnace must stay opaque.");
        await KeyStroke(Key.Bracketleft);
        await KeyStroke(Key.Bracketleft);
    }
}
