using System;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>Frames actual deer visits and hoofprints in the release build.</summary>
internal sealed class DeerReview(World world, WorldView view) {
    public void Show(string scene) {
        if (scene == "wolf-recovery") { ShowCarcassRecovery(); return; }
        if (scene is "wolf-hunt" or "wolf-kill" or "wolf-feeding" or "wolf-guard" or "wolf-eaten") { ShowWolfDeer(scene); return; }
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
            if (Launch.Has("--deer-auto")) view.GetTree().CreateTimer(1.6).Timeout += () => PointAt(deer, MouseButton.Right, .26f);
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
        if (Launch.Has("--deer-auto")) tree.CreateTimer(2.15).Timeout += () => {
            if (deer.Activity == DeerActivity.Downed) PointAt(deer, MouseButton.Left, .26f);
        };
        tree.CreateTimer(2.4).Timeout += () => {
            tree.ProcessFrame -= FollowDeer;
            GD.Print($"Deer review after the bite: {deer.Activity}, wolf kill {deer.DownedByWolf}, wolf {wolf.Mode}.");
        };

        void FollowDeer() {
            world.Player = deer.Pos + toward.Orthogonal() * watchFrom;
            view.CameraOn = deer.Pos.Lerp(wolf.Pos, .35f);
        }
    }

    private void ShowCarcassRecovery() {
        var at = Terrain.Point(105, 0);
        world.S.Things.RemoveAll(t => t.CaveFloor == null && t.Kind != ThingKind.Water && t.Pos.DistanceSquaredTo(at) < 12 * 12);
        world.Player = at + Vector2.Down * 1.35f;
        world.S.Time = world.Data.DaySeconds - 5;
        for (int route = 0; route < DeerHabitat.RouteCount; route++)
            world.S.ValleyDeer.Add(new ValleyDeer {
                Id = route + 1,
                Route = route,
                Antlers = route % 3 == 0,
                Pos = at + Vector2.Right * (route * 2.15f),
                Health = 0,
                Activity = DeerActivity.Downed,
            });
        // The review loads its own world with the fields an already downed deer has in the shipped save.
        string scratchSave = world.Serialize();
        if (Launch.Value("--deer-scratch-save") is string path) System.IO.File.WriteAllText(path, scratchSave);
        world.Deserialize(scratchSave);
        var carcass = world.Deer.Find(1)!;
        int before = world.Backpack["raw_meat"];
        int day = world.Day;
        view.LitAt = world.Data.DaySeconds * .25f;
        view.CameraOn = at + Vector2.Right * 3.6f;
        view.Zoom = Launch.Number("--zoom", 1.7f);
        view.CameraPitch = Launch.Number("--camera-pitch", 47);
        view.CameraTurn = Launch.Number("--camera-turn", -45);
        if (!Launch.Has("--deer-auto")) return;
        var tree = view.GetTree();
        tree.CreateTimer(.9).Timeout += () => PointAt(carcass, MouseButton.Left, .26f);
        tree.CreateTimer(2).Timeout += () => PointAt(carcass, MouseButton.Right, .26f);
        tree.CreateTimer(3.25).Timeout += () => {
            if (world.Backpack["raw_meat"] != before + 4 || carcass.MeatLeft != 0 || world.Day != day)
                GD.PushError("The review should recover meat and keep the empty deer on the ground until dawn.");
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Tab, Pressed = true });
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Tab, Pressed = false });
        };
        tree.CreateTimer(5.7).Timeout += () => {
            if (world.Deer.Find(1) is not { Activity: DeerActivity.Entering } visitor ||
                world.Deer.Herd.Count(d => d is { Activity: DeerActivity.Downed, MeatLeft: 4 }) != 4) {
                GD.PushError("At dawn the route should have a new visitor beside four untouched carcasses.");
                return;
            }
            if (!Launch.Has("--deer-follow-visitor")) return;
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Tab, Pressed = true });
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Tab, Pressed = false });
            // Let the visitor cross the high rock steps before watching it reach the valley floor.
            Advance(55, () => Terrain.FromMountains(visitor.Pos) > 2.5f);
            if (Terrain.FromMountains(visitor.Pos) <= 2.5f) {
                GD.PushError("The review visitor did not descend the freed route to the valley floor.");
                return;
            }
            float towardValley = -MathF.Sign(Terrain.Across(visitor.Pos));
            view.CameraTurn = towardValley * 55;
            view.CameraPitch = 57;
            view.Zoom = 2.25f;
            tree.ProcessFrame += FollowVisitor;
            tree.CreateTimer(3).Timeout += () => tree.ProcessFrame -= FollowVisitor;

            void FollowVisitor() {
                view.CameraOn = visitor.Pos + towardValley * Terrain.Sideways * 1.7f;
                view.ReviewCameraLift = ValleyGround.CliffHeight(visitor.Pos) + .45f;
                world.Player = visitor.Pos + towardValley * Terrain.Sideways * 14;
            }
        };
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

    private void Advance(float seconds, Func<bool>? until = null, float step = .1f) {
        for (float elapsed = 0; elapsed < seconds && until?.Invoke() != true; elapsed += step)
            world.Tick(step);
    }
}
