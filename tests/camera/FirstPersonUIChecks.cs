using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static ModelSteps;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunFirstPersonUIChecks(bool inGame) {
        if (!inGame) {
            await TestClean(CheckFirstPersonPreviewIsOnlyInOptions);
            return;
        }
        await TestClean(CheckFirstPersonDrawsDistantThingsAndTheLocalBody);
        await TestClean(CheckFirstPersonKeepsTheOverheadCabinMemory);
        await TestClean(CheckFirstPersonTurnsWalksSwingsAndSelects);
        await TestClean(CheckFirstPersonFollowsTheEyesThroughACave);
    }

    private async Task CheckFirstPersonPreviewIsOnlyInOptions() {
        Require(FirstPersonPreviewOption() == null && !HasLabel(startMenu.Screen, "First-person preview"),
            "The start menu should not show First-person preview.");
        await Click(FindButton(startMenu.Screen, "Options")!);
        Require(HasLabel(startMenu.Screen, "First-person preview") && FirstPersonPreviewOption() is { ButtonPressed: false },
            "Options should show First-person preview switched off at launch.");
        await Click(FindButton(startMenu.Screen, "Back · Esc")!);
    }

    /// <summary>The preview draws objects outside the explored area and shows the player's body from eye level.</summary>
    private async Task CheckFirstPersonDrawsDistantThingsAndTheLocalBody() {
        var distant = Hosted.Add(ThingKind.Chest, world.Player - new Vector2(25, 25));
        await Until(() => world.Find(distant.Id) != null, "the distant chest reaching the window", 2);
        Require(!world.Explored(distant.Pos), "The distant chest must be outside explored ground.");
        Require(view.PropOf(distant.Id)?.Root.IsVisibleInTree() != true, "Unexplored chests should be hidden in the overhead view.");
        var environment = view.GetWorld3D().Environment;
        var overheadSky = environment.Sky;
        await ToggleFirstPersonPreviewInPauseMenu();
        Require(environment.BackgroundMode == Environment.BGMode.Sky && environment.Sky != overheadSky,
            "First person should draw its own sky.");
        Require(view.PropOf(distant.Id)?.Root.IsVisibleInTree() == true, "First person should show the distant chest.");
        var camera = GetViewport().GetCamera3D();
        Require(AllMeshes(view.PlayerRig.Torso).Any(part => part.IsVisibleInTree() && (part.Layers & camera.CullMask) != 0),
            "The player's body must be visible from the first-person camera.");
        await ToggleFirstPersonPreviewInPauseMenu();
        Require(environment.BackgroundMode == Environment.BGMode.Color && environment.Sky == overheadSky,
            "Overhead view should restore its original lighting and switch off the visible sky.");
        Require(view.PropOf(distant.Id)?.Root.IsVisibleInTree() != true, "Returning overhead should hide unexplored objects again.");
        RemoveThings(Hosted, t => t == distant);
        await Until(() => world.Find(distant.Id) == null, "the distant chest removed", 2);
    }

    /// <summary>The preview follows the eyes down to a crawl and keeps the surface sky outside.</summary>
    private async Task CheckFirstPersonFollowsTheEyesThroughACave() {
        var home = world.Player;
        var camera = GetViewport().GetCamera3D();
        var environment = view.GetWorld3D().Environment;
        var crawl = ValleyCaves.Map.Tunnels[ValleyCaves.DenCrawls[0]];
        var cramped = crawl.At(crawl.Length / 2);
        try {
            WarpIntoCave(HostedMe, cramped, 0);
            await Until(() => world.Caves.Stance == CaveStance.Crawling, "the player down on hands and knees", 5);
            await ToggleFirstPersonPreviewInPauseMenu();
            await Until(() => camera.Projection == Camera3D.ProjectionType.Perspective &&
                camera.Position.DistanceTo(view.PlayerRig.EyePosition) < .01f && camera.Position.Y < world.Caves.Floor + 1,
                "looking out from the crawling player's eyes", 5);
            Require(environment.BackgroundMode == Environment.BGMode.Color && environment.BackgroundColor == Colors.Black,
                "looking up from inside the cave should show no sky");
            WarpIntoCave(HostedMe, ValleyCaves.Campfire + Vector3.Right * 1.5f, 0);
            await Until(() => world.Caves.Stance == CaveStance.Standing && camera.Position.Y > world.Caves.Floor + 1.4f,
                "the eyes rising to standing height in the campfire room", 5);
            var start = world.Player;
            var forward = view.FirstPersonForward;
            await HoldKeyUntil(Key.W, () => world.Player.DistanceTo(start) > .12f, "walking forward in the campfire room");
            Require((world.Player - start).Normalized().Dot(forward) > .8f, "walking underground should follow the view");
            var floor = world.Player + forward;
            Require(view.TryGroundPoint(view.Screen(floor, world.Caves.Floor), out var hit) && hit.DistanceTo(floor) < .05f,
                "the pointer should meet the cave floor in front of the player");
            WarpOutOfCave(HostedMe, home);
            await Until(() => !world.Caves.Underground && environment.BackgroundMode == Environment.BGMode.Sky &&
                camera.Projection == Camera3D.ProjectionType.Perspective, "the sky returning outside in first person", 5);
        } finally {
            if (FirstPersonPreview) await ToggleFirstPersonPreviewInPauseMenu();
            WarpOutOfCave(HostedMe, home);
            await Until(() => !world.Caves.Underground && world.Player.DistanceTo(home) < .01f, "the player back outside where they started", 2);
        }
    }

    /// <summary>A barrel added to a distant cabin does not appear in the player's earlier overhead memory.</summary>
    private async Task CheckFirstPersonKeepsTheOverheadCabinMemory() {
        var home = world.Player;
        var cabin = Hosted.Add(ThingKind.Hut, home + Vector2.Down * 3);
        await Until(() => view.PropOf(cabin.Id) is HutProp { Shown: true }, "the cabin showing before going out of sight", 2);
        Require(view.PropOf(cabin.Id) is HutProp { RoofBarrel.Visible: false }, "The cabin should start without a roof barrel.");
        var distant = home + new Vector2(-25, 25);
        Warp(Hosted, distant);
        await Until(() => world.Player.DistanceTo(distant) < .1f, "moving beyond the cabin's sight circle", 2);
        cabin.Inventory.Add(Barrel.Item, 1);
        await ToggleFirstPersonPreviewInPauseMenu();
        await ToggleFirstPersonPreviewInPauseMenu();
        Require(view.PropOf(cabin.Id) is HutProp { RoofBarrel.Visible: false },
            "The overhead cabin memory should not show the barrel that was added out of sight.");
        RemoveThings(Hosted, t => t == cabin);
        await WarpAndWait(home);
    }

    /// <summary>Mouse look steers the player and their swings and points clicks at a station.</summary>
    private async Task CheckFirstPersonTurnsWalksSwingsAndSelects() {
        var home = world.Player;
        var bench = Hosted.Add(ThingKind.Bench, home + new Vector2(2.6f, -2.6f));
        await ToggleFirstPersonPreviewInPauseMenu();
        var camera = GetViewport().GetCamera3D();
        Require(camera.Projection == Camera3D.ProjectionType.Perspective, "The preview must switch to the eye-level camera.");
        // Turning 90° right from the starting direction makes the player look toward the bench.
        var center = GetViewport().GetVisibleRect().GetCenter();
        var window = GetViewport().GetFinalTransform();
        Input.ParseInputEvent(new InputEventMouseMotion {
            Position = window * center,
            GlobalPosition = window * center,
            Relative = window.BasisXform(new Vector2(628, 0))
        });
        await Until(() => view.FirstPersonForward.Dot(world.Player.DirectionTo(bench.Pos)) > .98f, "mouse look turning toward the bench", 2);
        var worker = AddWorker(Hosted, home + new Vector2(3.5f, -3.5f));
        await Until(() => view.PickWorker(center)?.Id == worker.Id, "the worker lining up behind the bench", 2);
        Require(view.PickWorker(center)?.Id == worker.Id, "The worker must be lined up behind the bench for this check.");
        await Click(center);
        Require(Shows(bench), "A first-person click must select the bench in front of the worker.");
        Hosted.Fire(worker);
        await CloseWithEsc();
        await SwingWhileWalkingForward(home);
        await ToggleFirstPersonPreviewInPauseMenu();
        Require(camera.Projection == Camera3D.ProjectionType.Orthogonal, "Switching off the preview must restore the overhead camera.");
        RemoveThings(Hosted, t => t == bench);
        await WarpAndWait(home);
    }
}
