using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunOverheadCameraUIChecks() {
        await TestClean(CheckOverheadCameraGlidesThroughIntermediateAngles);
        await TestClean(CheckQuickBracketPressesKeepTurningInThePressedDirection);
        await TestClean(CheckBracketKeysTurnTheOverheadCameraAroundThePlayer);
        await TestClean(CheckWalkingAndPickingFollowTheCameraDuringATurn);
        await TestClean(CheckWalkingFollowsBufferedTurnsThroughASlowFrame);
        await TestClean(CheckOverheadCameraTurnsUndergroundAndKeepsItsAngleOutside);
        await TestClean(CheckBracketsDoNotTurnTheFirstPersonCamera);
        await Test(CheckCanopyFadingFollowsTheTurnedView);
    }

    private async Task CheckOverheadCameraGlidesThroughIntermediateAngles() {
        var camera = GetViewport().GetCamera3D();
        var start = camera.GlobalBasis.Z;
        Vector3 right = new(start.X, start.Y, -start.Z);
        var centre = view.Screen(world.Player);
        float size = camera.Size;
        TapCameraTurn(Key.Bracketright);
        await Until(() => !camera.GlobalBasis.Z.IsEqualApprox(start), "the overhead camera starting its turn", 2);
        var intermediate = camera.GlobalBasis.Z;
        Require(intermediate.X > start.X && intermediate.Z < start.Z && !intermediate.IsEqualApprox(right),
            "The overhead camera must pass through an intermediate angle instead of snapping to the next quarter turn.");
        Require(camera.Size == size && view.Screen(world.Player).DistanceTo(centre) < .1f,
            "The player must stay in place on screen at the same zoom during the turn.");
        await WaitForCameraTurn(right, "the overhead camera reaching its quarter turn");
        TapCameraTurn(Key.Bracketleft);
        await WaitForCameraTurn(start, "the overhead camera returning to its start");
    }

    private async Task CheckQuickBracketPressesKeepTurningInThePressedDirection() {
        var camera = GetViewport().GetCamera3D();
        var start = camera.GlobalBasis.Z;
        for (int i = 0; i < 3; i++) TapCameraTurn(Key.Bracketright);
        await Until(() => !camera.GlobalBasis.Z.IsEqualApprox(start), "the overhead camera taking the quick presses", 2);
        var step = camera.GlobalBasis.Z;
        Require(new Vector2(start.X, start.Z).Cross(new Vector2(step.X, step.Z)) < 0,
            "Three quick right turns must start turning right, not take a shortcut to the left.");
        await WaitForCameraTurn(new Vector3(-start.X, start.Y, start.Z), "the overhead camera finishing three right turns");
        TapCameraTurn(Key.Bracketright);
        await WaitForCameraTurn(start, "the overhead camera finishing its full turn");
    }

    private async Task CheckBracketKeysTurnTheOverheadCameraAroundThePlayer() {
        var camera = GetViewport().GetCamera3D();
        var home = world.Player;
        var start = camera.GlobalBasis.Z;
        var centre = view.Screen(home);
        await Wheel(centre, MouseButton.WheelUp);
        float size = camera.Size;

        await KeyStroke(Key.Bracketleft);
        await WaitForCameraTurn(new Vector3(-start.X, start.Y, start.Z), "the left quarter turn");
        var left = camera.GlobalBasis.Z;
        Require(left.X < -.6f && left.Z > .6f, "The left bracket must turn the overhead camera a quarter turn.");
        Require(Mathf.IsEqualApprox(left.Y, start.Y), "Turning must leave the camera pitch unchanged.");
        Require(Mathf.IsEqualApprox(camera.Size, size) && view.Screen(home).DistanceTo(centre) < .1f,
            "Turning must keep the player in place on screen at the same zoom.");

        await KeyStroke(Key.Bracketright);
        await WaitForCameraTurn(start, "the right bracket undoing the left bracket's turn");
        await KeyStroke(Key.Bracketright);
        await WaitForCameraTurn(new Vector3(start.X, start.Y, -start.Z), "the right quarter turn");
        var right = camera.GlobalBasis.Z;
        Require(right.X > .6f && right.Z < -.6f, "The right bracket must turn a quarter turn the other way.");
        for (int i = 0; i < 3; i++) await KeyStroke(Key.Bracketright);
        await WaitForCameraTurn(start, "four right turns bringing the camera back to its starting view");
        await Wheel(centre);
    }

    private async Task CheckWalkingAndPickingFollowTheCameraDuringATurn() {
        var home = world.Player;
        var chest = Hosted.Add(ThingKind.Chest, home + new Vector2(-2, -1));
        await Until(() => view.PropOf(chest.Id) is { Shown: true }, "the chest drawn before the camera turns", 2);
        var camera = GetViewport().GetCamera3D();
        var start = camera.GlobalBasis.Z;

        TapCameraTurn(Key.Bracketright);
        await Until(() => camera.GlobalBasis.Z.Z < start.Z * .6f, "the camera turning away from the starting angle", 2);
        await WalkOneFrameWhileTurning();
        var angle = camera.GlobalBasis.Z;
        Require(!angle.IsEqualApprox(start) && !angle.IsEqualApprox(new Vector3(start.X, start.Y, -start.Z)),
            "The camera must still be between quarter turns when the player moves.");
        var walk = WorldView.To3(world.Player - home);
        float right = camera.GlobalBasis.X.Dot(walk);
        float up = camera.GlobalBasis.Y.Dot(walk);
        Require(up > 0 && Mathf.Abs(right) < up * .2f,
            $"W must walk up the screen during the turn, but moved right {right:0.0000} m and up {up:0.0000} m.");

        TapCameraTarget(camera.UnprojectPosition(WorldView.To3(chest.Pos, .25f)));
        await Until(() => Shows(chest), "the chest page opening from the click in the moving view", 2);
        Require(Shows(chest), "A click on a chest in the moving view must open its page.");
        await CloseWithEsc();
        TapCameraTurn(Key.Bracketleft);
        await WaitForCameraTurn(start, "restoring the camera after walking and picking");
        RemoveThings(Hosted, t => t == chest);
        await WarpAndWait(home);
    }

    private async Task CheckWalkingFollowsBufferedTurnsThroughASlowFrame() {
        var camera = GetViewport().GetCamera3D();
        var start = camera.GlobalBasis.Z;
        var home = world.Player;
        int frameLimit = Engine.MaxFps;
        try {
            Engine.MaxFps = 10;
            await Holding(Key.W, async () => {
                Input.FlushBufferedEvents();
                await Until(() => world.Player.DistanceTo(home) > .08f && GetProcessDeltaTime() >= .085,
                    "walking before the next slow frame", 2);
                var beforeTurn = world.Player;
                for (int i = 0; i < 3; i++) TapCameraTurn(Key.Bracketright);
                Input.FlushBufferedEvents();
                // The first frame after these presses is the slow frame the check measures.
                await Frames(1);
                Require(!camera.GlobalBasis.Z.IsEqualApprox(start), "The camera must move in the slow frame.");
                float up = camera.GlobalBasis.Y.Dot(WorldView.To3(world.Player - beforeTurn));
                Require(up > 0 && world.Me.Step != MoveStep.Brake, "Turning the camera during a slow frame must not reverse a held W.");
            });
        } finally {
            Input.FlushBufferedEvents();
            Engine.MaxFps = frameLimit;
        }
        await WaitForCameraTurn(new Vector3(-start.X, start.Y, start.Z), "finishing the three buffered right turns");
        TapCameraTurn(Key.Bracketright);
        await WaitForCameraTurn(start, "restoring the angle after the slow frame");
        await WarpAndWait(home);
    }

    private async Task CheckOverheadCameraTurnsUndergroundAndKeepsItsAngleOutside() {
        var home = world.Player;
        var camera = GetViewport().GetCamera3D();
        var start = camera.GlobalBasis.Z;
        var environment = camera.GetWorld3D().Environment;
        float surfaceExposure = environment.TonemapExposure;
        WarpIntoCave(HostedMe, ValleyCaves.Campfire + Vector3.Right * 1.5f, 0);
        await Until(() => world.Caves.Underground && !Mathf.IsEqualApprox(environment.TonemapExposure, surfaceExposure),
            "the overhead view showing the campfire room", 2);

        TapCameraTurn(Key.Bracketleft);
        var turned = new Vector3(-start.X, start.Y, start.Z);
        await WaitForCameraTurn(turned, "turning the underground overhead view");
        WarpOutOfCave(HostedMe, home);
        await Until(() => !world.Caves.Underground && Mathf.IsEqualApprox(environment.TonemapExposure, surfaceExposure),
            "the overhead view showing the valley again", 2);
        Require(camera.GlobalBasis.Z.IsEqualApprox(turned), "Going back outside must preserve the underground camera angle.");
        TapCameraTurn(Key.Bracketright);
        await WaitForCameraTurn(start, "restoring the angle after leaving the cave");
    }

    private async Task CheckBracketsDoNotTurnTheFirstPersonCamera() {
        var camera = GetViewport().GetCamera3D();
        var start = camera.GlobalBasis.Z;
        await KeyStroke(Key.Bracketleft);
        await WaitForCameraTurn(new Vector3(-start.X, start.Y, start.Z), "turning before switching to first person");
        var overhead = camera.GlobalBasis.Z;
        await ToggleFirstPersonPreviewInPauseMenu();
        var firstPerson = camera.GlobalBasis.Z;
        await KeyStroke(Key.Bracketright);
        Require(camera.GlobalBasis.Z.IsEqualApprox(firstPerson), "Bracket keys must not turn the first-person view.");
        await ToggleFirstPersonPreviewInPauseMenu();
        Require(camera.GlobalBasis.Z.IsEqualApprox(overhead), "Returning overhead must restore the chosen camera angle.");
        await KeyStroke(Key.Bracketright);
        await WaitForCameraTurn(start, "restoring the camera after returning from first person");
    }

    private async Task CheckCanopyFadingFollowsTheTurnedView() {
        var furnace = new Thing { Kind = ThingKind.Reinforced, Pos = world.Player };
        var tree = new Thing { Kind = ThingKind.Tree, Pos = world.Player - Vector2.One };
        var start = GetViewport().GetCamera3D().GlobalBasis.Z;
        await KeyStroke(Key.Bracketright);
        await KeyStroke(Key.Bracketright);
        await WaitForCameraTurn(new Vector3(-start.X, start.Y, -start.Z), "viewing the trees from the opposite side");
        Require(view.TreeCanopyCoversThing(tree, furnace), "The canopy now in front of the furnace must fade.");
        tree.Pos = world.Player + Vector2.One;
        Require(!view.TreeCanopyCoversThing(tree, furnace), "The canopy now behind the furnace must stay opaque.");
        await KeyStroke(Key.Bracketleft);
        await KeyStroke(Key.Bracketleft);
        await WaitForCameraTurn(start, "restoring the camera after viewing the trees");
    }
}
