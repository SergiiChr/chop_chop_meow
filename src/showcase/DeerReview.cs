using System;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>Frames actual deer visits and hoofprints in the release build.</summary>
internal sealed class DeerReview(World world, WorldView view) {
    public void Show(string scene) {
        if (scene is "flee" or "kick" or "charge" or "impale" or "hunt" or "targeting") { ShowHunt(scene); return; }
        var at = Terrain.Spawn - Terrain.Sideways * 10;
        world.Player = at + Terrain.Seaward * 7;
        world.S.Things.RemoveAll(t => t.CaveFloor == null && (t.Kind == ThingKind.Berries || t.Pos.DistanceTo(at) < 6));
        // A browse takes the bush from its fullest drawn stage to the next one.
        var bush = world.Add(ThingKind.Berries, at, 19);
        if (scene is "wolves" or "fewer-wolves") {
            if (scene == "fewer-wolves")
                for (int i = 0; i < 4; i++) world.WolfPatrols.Blast(WolfPatrols.Dens[i].Mouth, null);
            world.Player = Terrain.Point(124, 0);
            world.S.Time = world.Data.DuskStarts * world.Data.DaySeconds;
            Advance(38);
        } else {
            world.S.Time = world.Data.DaySeconds * .28f;
            if (scene == "slope") {
                Advance(4);
            } else if (scene == "climb") {
                // Low wolf pressure brings out the stag on the sunlit eastern approach.
                for (int i = 0; i < 4; i++) world.WolfPatrols.Blast(WolfPatrols.Dens[i].Mouth, null);
                Advance(230, () => world.Deer.Find(4) is { Activity: DeerActivity.Leaving } deer &&
                    Terrain.FromMountains(deer.Pos) < -5.75f);
            } else {
                bool NearBush(ValleyDeer d) => d.Bush == bush.Id && (d.Activity == DeerActivity.Browsing ||
                    scene == "browse" && d.Pos.DistanceSquaredTo(at) < 1.4f * 1.4f);
                Advance(80, () => world.Deer.Herd.Any(NearBush));
                if (!world.Deer.Herd.Any(NearBush))
                    throw new InvalidOperationException("No deer reached the review bush.");
                if (scene == "hoofprints") {
                    Advance(4);
                    world.S.Time = world.Data.DaySeconds + world.Data.HourSeconds * 1.5f;
                }
            }
        }
        var subject = scene == "climb" ? world.Deer.Find(4) ?? throw new InvalidOperationException("No stag climbed the eastern approach.")
            : world.Deer.Herd.OrderBy(d => d.Id).First();
        bool mountain = scene is "slope" or "climb";
        view.CameraOn = mountain ? subject.Pos + Terrain.Sideways * 1.7f : at - Terrain.Sideways * .5f;
        if (mountain) {
            float across = Terrain.Across(subject.Pos);
            world.Player = Terrain.Point(Terrain.Along(subject.Pos), across - MathF.Sign(across) * 14);
            view.ReviewCameraLift = ValleyGround.CliffHeight(subject.Pos) + .55f;
        }
        if (scene == "climb") {
            view.CameraOn = subject.Pos - Terrain.Seaward * 4.4f + Terrain.Sideways;
            view.ReviewCameraLift += 1.85f;
            view.LitAt = world.Data.DaySeconds * .35f;
        }
        if (scene is "wolves" or "fewer-wolves") world.Player = at + Terrain.Seaward * 7;
        if (scene == "browse") view.ReviewCameraLift = .42f;
        view.Zoom = Launch.Number("--zoom", scene == "climb" ? 1.62f : mountain ? 1.8f : 4.2f);
        view.CameraTurn = Launch.Number("--camera-turn", scene == "climb" ? -88 : 0);
        view.CameraPitch = Launch.Number("--camera-pitch", scene == "hoofprints" ? 60 : scene == "climb" ? 28 : 37);
        GD.Print($"Deer review {scene}: {world.Deer.Herd.Count} deer visiting, {world.Deer.Herd.Count(d => Terrain.FromMountains(d.Pos) > 0)} on the valley floor, {world.Wolves.Count} wolves, {bush.Remaining} berries, {world.Deer.Hoofprints.Count} hoofprint trails.");
    }

    private void ShowHunt(string scene) {
        world.S.Time = world.Data.DaySeconds * .28f;
        var at = Terrain.Point(105, 0);
        world.Player = at - Terrain.Seaward * 15;
        Advance(8);
        bool targeting = scene == "targeting";
        var subject = world.Deer.Herd.Single(d => d.Antlers == (scene != "kick" && !targeting));
        var other = world.Deer.Herd.Single(d => d != subject);
        view.CameraTurn = Launch.Number("--camera-turn", 0);
        view.CameraPitch = Launch.Number("--camera-pitch", 36);
        view.Zoom = Launch.Number("--zoom", scene == "flee" ? 1.4f : 2.5f);
        var toward = PlayerControl.KeyDirection(1, 0);
        view.CameraOn = at - toward * 2;
        world.S.Things.RemoveAll(t => t.CaveFloor == null && t.Kind != ThingKind.Water && t.Pos.DistanceSquaredTo(at) < 25 * 25);
        Place(subject, at, -toward);
        bool support = scene is "kick" or "charge" or "impale" or "targeting";
        Place(other, at + toward.Orthogonal() * (support ? 5.5f : 20), -toward);
        world.Player = at - toward * (scene == "hunt" ? 5.2f : 6.3f);
        world.SelectInHand("steel_axe");
        if (scene == "impale") world.S.Health = World.TakedownHealth;
        if (targeting) {
            world.Player = at - toward * 1.25f;
            subject.Health = 15;
            world.S.Workers.Add(new Worker { Id = world.S.NextId++, Name = "Worker", WageDebt = 1, Pos = at + toward * .78f + toward.Orthogonal() * .26f });
            view.FirstPersonPreview = true;
            view.Face(toward);
            view.Look(new Vector2(0, 95));
            if (Launch.Has("--deer-auto")) {
                view.GetTree().CreateTimer(1.0).Timeout += () => PointAt(subject, MouseButton.Left, DeerBody.ChestHeight);
                view.GetTree().CreateTimer(2.1).Timeout += () => PointAt(subject, MouseButton.Right, DeerBody.ChestHeight);
            }
            return;
        }
        if (scene == "hunt") {
            var gun = world.Shotguns.NewEmpty();
            gun.Contents!.Add(Shotguns.Shell, Shotguns.Barrels);
            world.S.Backpack.Add(gun);
            world.SelectInHand(gun.Key);
        }
        if (!Launch.Has("--deer-auto")) return;
        view.GetTree().CreateTimer(.65).Timeout += () => PointAt(subject, MouseButton.Left, DeerBody.ChestHeight);
        // Start within the appropriate distance once the camera has had time to settle, then let the world handle the encounter.
        view.GetTree().CreateTimer(1.2).Timeout += () => {
            if (scene == "hunt") {
                PointAt(subject, MouseButton.Right, DeerBody.ChestHeight);
            } else if (scene == "flee") {
                var keys = new WalkKeys();
                keys.Hold(1, 0, sprint: true);
                view.GetTree().CreateTimer(1.25).Timeout += () => keys.Hold();
            } else world.Player = at - toward * (scene == "kick" ? .84f : 4.2f);
        };
        if (scene == "hunt")
            view.GetTree().CreateTimer(2.25).Timeout += () => PointAt(subject, MouseButton.Left, .26f);
    }

    private void PointAt(ValleyDeer deer, MouseButton button, float height) {
        var screen = view.GetViewport().GetFinalTransform() * view.Screen(deer.Pos, height);
        Input.ParseInputEvent(new InputEventMouseMotion { Position = screen, GlobalPosition = screen });
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = button, Pressed = true, Position = screen, GlobalPosition = screen });
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = button, Pressed = false, Position = screen, GlobalPosition = screen });
    }

    private void Place(ValleyDeer deer, Vector2 at, Vector2 facing) {
        deer.Pos = at;
        deer.Heading = facing.Angle();
        deer.Distance = 0;
        deer.Activity = DeerActivity.Foraging;
        deer.Goal = Vector2.Zero;
        deer.Bush = 0;
        deer.Until = world.Time + 45;
    }

    private void Advance(float seconds, Func<bool>? until = null) {
        for (float elapsed = 0; elapsed < seconds && until?.Invoke() != true; elapsed += .1f)
            world.Tick(.1f);
    }
}
