using System;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>Frames actual deer visits and hoofprints in the release build.</summary>
internal sealed class DeerReview(World world, WorldView view) {
    public void Show(string scene) {
        if (scene is "wolf-hunt" or "wolf-kill" or "wolf-feeding" or "wolf-guard" or "wolf-eaten") { ShowWolfDeer(scene); return; }
        if (scene is "flee" or "kick" or "charge" or "hunt") { ShowHunt(scene); return; }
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
            if (scene == "slope")
                Advance(4);
            else {
                Advance(80, () => world.Deer.Herd.Any(d => d.Bush == bush.Id && d.Activity == DeerActivity.Browsing));
                if (!world.Deer.Herd.Any(d => d.Bush == bush.Id && d.Activity == DeerActivity.Browsing))
                    throw new InvalidOperationException("No deer reached the review bush.");
                if (scene == "tracks") {
                    Advance(4);
                    world.S.Time = world.Data.DaySeconds + world.Data.HourSeconds * 1.5f;
                }
            }
        }
        var subject = world.Deer.Herd.OrderBy(d => d.Id).First();
        view.CameraOn = scene == "slope" ? subject.Pos + Terrain.Sideways * 3 : at - Terrain.Sideways * .5f;
        if (scene == "slope") {
            world.Player = Terrain.Point(Terrain.Along(subject.Pos), Terrain.Across(subject.Pos) + 14);
            view.ReviewCameraLift = 7;
        }
        if (scene is "wolves" or "fewer-wolves") world.Player = at + Terrain.Seaward * 7;
        view.Zoom = Launch.Number("--zoom", scene == "slope" ? 2.1f : 4.6f);
        view.CameraTurn = Launch.Number("--camera-turn", 0);
        view.CameraPitch = Launch.Number("--camera-pitch", scene == "tracks" ? 60 : 37);
        GD.Print($"Deer review {scene}: {world.Deer.Herd.Count} deer visiting, {world.Deer.Herd.Count(d => Terrain.FromMountains(d.Pos) > 0)} on the valley floor, {world.Wolves.Count} wolves, {bush.Remaining} berries, {world.Deer.Hoofprints.Count} hoofprint trails.");
    }

    private void ShowWolfDeer(string scene) {
        var at = Terrain.Point(105, 0);
        var toward = Vector2.Right;
        var away = Terrain.Point(30, 0);
        world.Player = away;
        world.S.Time = world.Data.DaySeconds * world.Data.DuskStarts + 1;
        world.S.DensOut = (1 << WolfPatrols.Dens.Length) - 1;
        world.S.DenHours = 24;
        world.S.Things.RemoveAll(t => t.CaveFloor == null && t.Kind != ThingKind.Water && t.Pos.DistanceSquaredTo(at) < 35 * 35);
        Advance(8);
        var deer = world.Deer.Herd.First(d => d.Antlers);
        foreach (var other in world.Deer.Herd) Place(other, at + toward.Orthogonal() * 24, toward);
        Place(deer, at, toward);
        bool playerKill = scene is "wolf-feeding" or "wolf-guard" or "wolf-eaten";
        if (playerKill) {
            var gun = world.Shotguns.NewEmpty();
            gun.Contents!.Add(Shotguns.Shell, Shotguns.Barrels);
            world.S.Backpack.Add(gun);
            world.Player = at - toward * 3.8f;
            var (way, pitch) = world.Shotguns.AimAt(at, world.WalkingHeight(at) + DeerBody.ChestHeight);
            world.Shotguns.Shoot(way, pitch, gun.Key);
            if (deer.Activity != DeerActivity.Downed) throw new InvalidOperationException("The review shot did not bring down the deer.");
            world.Player = away;
        }

        var wolf = new Wolf { Pos = at - toward * (playerKill ? 4 : 8), Heading = toward.Angle() };
        world.S.Wolves.Add(wolf);
        if (scene == "wolf-hunt") {
            Advance(18, () => deer.Health < 40 && wolf.Mode == WolfMode.HuntDeer && wolf.Snap > WolfSnap.Flight, step: .25f);
            if (wolf.Snap <= WolfSnap.Flight) throw new InvalidOperationException($"No wolf lined up the final bite in the review clearing. Deer health: {deer.Health}.");
        } else if (scene == "wolf-kill") {
            Advance(18, () => deer.DownedByWolf, step: .25f);
            if (!deer.DownedByWolf) throw new InvalidOperationException("No wolf brought down the deer in the review clearing.");
            Advance(.4f);
        } else {
            Advance(12, () => wolf.Feeding);
            if (!wolf.Feeding) throw new InvalidOperationException("The wolf did not start feeding on the player's kill.");
            if (scene == "wolf-eaten") {
                Advance(world.Data.HourSeconds + 2, () => deer.MeatLeft == 0);
                if (deer.MeatLeft > 0) throw new InvalidOperationException("The wolf did not finish eating the deer.");
            }
        }

        var spot = deer.Pos;
        if (scene == "wolf-eaten") {
            // Light the already empty carcass so it can be inspected in the dark.
            world.Add(ThingKind.Campfire, spot + Vector2.Up * 3.3f).Burn = world.Data.HourSeconds;
        }
        float watchFrom = scene switch { "wolf-guard" => 2.7f, "wolf-eaten" => 1.4f, "wolf-hunt" => 17, _ => 8 };
        world.Player = spot + toward.Orthogonal() * watchFrom;
        view.CameraOn = scene switch { "wolf-hunt" => wolf.Pos.Lerp(spot, .65f), "wolf-guard" => spot.Lerp(world.Player, .3f), _ => spot };
        view.CameraTurn = Launch.Number("--camera-turn", 0);
        view.CameraPitch = Launch.Number("--camera-pitch", 39);
        view.Zoom = Launch.Number("--zoom", scene == "wolf-guard" ? 2.8f : 3.5f);
        GD.Print($"Deer review {scene}: deer {deer.Id}, {deer.Activity}, wolf kill {deer.DownedByWolf}, meat left {deer.MeatLeft}, wolf {wolf.Mode}, feeding {wolf.Feeding}, last feeding night {world.WolfPatrols.LastDeerFeedingNight}.");
        if (scene != "wolf-hunt") return;
        var tree = view.GetTree();
        tree.ProcessFrame += FollowDeer;
        tree.CreateTimer(2.4).Timeout += () => {
            tree.ProcessFrame -= FollowDeer;
            GD.Print($"Deer review after the bite: {deer.Activity}, wolf kill {deer.DownedByWolf}, wolf {wolf.Mode}.");
        };

        void FollowDeer() {
            world.Player = deer.Pos + toward.Orthogonal() * watchFrom;
            view.CameraOn = deer.Pos.Lerp(wolf.Pos, .35f);
        }
    }

    private void ShowHunt(string scene) {
        world.S.Time = world.Data.DaySeconds * .28f;
        var at = Terrain.Point(105, 0);
        world.Player = at - Terrain.Seaward * 15;
        Advance(8);
        var subject = world.Deer.Herd.Single(d => d.Antlers == (scene != "kick"));
        var other = world.Deer.Herd.Single(d => d != subject);
        view.CameraTurn = Launch.Number("--camera-turn", 0);
        view.CameraPitch = Launch.Number("--camera-pitch", 36);
        view.Zoom = Launch.Number("--zoom", scene == "flee" ? 1.4f : 2.5f);
        var toward = PlayerControl.KeyDirection(1, 0);
        view.CameraOn = at - toward * 2;
        world.S.Things.RemoveAll(t => t.CaveFloor == null && t.Kind != ThingKind.Water && t.Pos.DistanceSquaredTo(at) < 25 * 25);
        Place(subject, at, -toward);
        bool support = scene is "kick" or "charge";
        Place(other, at + toward.Orthogonal() * (support ? 5.5f : 20), -toward);
        world.Player = at - toward * (scene == "hunt" ? 5.2f : 6.3f);
        world.SelectInHand("steel_axe");
        if (scene == "hunt") {
            var gun = world.Shotguns.NewEmpty();
            gun.Contents!.Add(Shotguns.Shell, Shotguns.Barrels);
            world.S.Backpack.Add(gun);
            world.SelectInHand(gun.Key);
        }
        if (!Launch.Has("--deer-auto")) return;
        // Start within the appropriate distance once the camera has had time to settle, then let the world handle the encounter.
        view.GetTree().CreateTimer(1.2).Timeout += () => {
            if (scene == "hunt") {
                var screen = view.Screen(subject.Pos, DeerBody.ChestHeight);
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true, Position = screen });
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = false, Position = screen });
            } else world.Player = at - toward * (scene == "kick" ? .84f : 4.2f);
        };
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

    private void Advance(float seconds, Func<bool>? until = null, float step = .1f) {
        for (float elapsed = 0; elapsed < seconds && until?.Invoke() != true; elapsed += step)
            world.Tick(step);
    }
}
