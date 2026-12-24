using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static DeerSteps;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    private Task RunDeerUIChecks() => TestClean(CheckFirstPersonTargetsADeerInFrontOfAWorker);

    /// <summary>Inspection and an axe swing reach the nearer deer when both bodies are under the first-person pointer.</summary>
    private async Task CheckFirstPersonTargetsADeerInFrontOfAWorker() {
        var home = world.Player;
        var at = Terrain.Point(105, 0);
        var toward = PlayerControl.KeyDirection(1, 0);
        SafeTick(Hosted, 25, until: () => Hosted.Deer.Herd.Any(d => d.Antlers) && Hosted.Deer.Herd.Any(d => !d.Antlers));
        var doe = Hosted.Deer.Herd.First(d => !d.Antlers);
        StandDeer(Hosted, doe, at);
        StandDeer(Hosted, Hosted.Deer.Herd.First(d => d.Antlers), at + toward.Orthogonal() * 5.5f);
        RemoveThings(Hosted, t => t.Kind == ThingKind.Tree && t.Pos.DistanceSquaredTo(at) < 9);
        var worker = AddWorker(Hosted, at + toward * .78f + toward.Orthogonal() * .26f);
        worker.WageDebt = 1;
        int activeSlot = world.ActiveHotbar;
        string boundItem = world.HotbarItem(8);
        var camera = GetViewport().GetCamera3D();
        Vector2? previousFacing = null;
        float previousPitch = 0;
        bool gaveAxe = Hosted.Backpack["steel_axe"] == 0 && Give(Hosted, "steel_axe") == 1;
        SetHotbarSlot(Hosted, 8, "steel_axe");
        try {
            await WarpAndWait(at - toward * 1.25f);
            await ToggleFirstPersonPreviewInPauseMenu();
            view.Screen(at);
            previousFacing = view.FirstPersonForward;
            previousPitch = camera.Rotation.X;
            view.Face(toward);
            view.Screen(at);
            float height = ValleyGround.CliffHeight(at) + DeerBody.ChestHeight * DeerBody.HindSize;
            float pitch = Mathf.Atan2(height - camera.Position.Y, new Vector2(camera.Position.X, camera.Position.Z).DistanceTo(at));
            view.Look(new Vector2(0, (camera.Rotation.X - pitch) / FirstPersonCamera.Sensitivity));
            var center = GetViewport().GetVisibleRect().GetCenter();
            await Until(() => world.HotbarItem(8) == "steel_axe" && view.PickWorker(center)?.Id == worker.Id &&
                view.PickDeer(center, float.MaxValue)?.Id == doe.Id, "a deer and a worker on the same first-person sightline", 3);
            await KeyStroke(Key.Key9);
            int posted = messages.Posted;
            await Click(center);
            await Until(() => messages.Posted > posted && messages.Last == "Aggression: High · Another deer is nearby.",
                "the nearer deer's Aggression appearing", 2);
            float health = doe.Health;
            await RightClickAt(GetViewport().GetFinalTransform() * center);
            await Until(() => doe.Health < health && worker.Health == Worker.FullHealth, "the axe striking the deer in front of the worker", 3);
        } finally {
            await CloseWithEsc();
            if (FirstPersonPreview) {
                if (previousFacing is Vector2 facing) {
                    view.Screen(at);
                    view.Face(facing);
                    view.Look(new Vector2(0, (camera.Rotation.X - previousPitch) / FirstPersonCamera.Sensitivity));
                }
                await ToggleFirstPersonPreviewInPauseMenu();
            }
            Hosted.Fire(worker);
            SetHotbarSlot(Hosted, 8, boundItem);
            world.SelectHotbar(activeSlot);
            if (gaveAxe) Drop(Hosted, "steel_axe");
            await WarpAndWait(home);
        }
    }
}
