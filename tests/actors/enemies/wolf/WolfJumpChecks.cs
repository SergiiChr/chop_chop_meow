using System;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WalkingSurfaceSteps;
using static WolfJumpSteps;
using static WorldSteps;

public static class WolfJumpChecks {
    public static void Run(GameData data) {
        Test(CheckAWolfJumpsUpToAPlayerOnALedgeAPersonCanClimb, data);
        Test(CheckAWolfRunsUpToAWallJump, data);
        Test(CheckAWolfJumpsBeforeBitingAcrossALedge, data);
        Test(CheckAnObliqueWallJumpPlantsEachPawOnTheFace, data);
        Test(CheckAWolfCanLeapFromASlope, data);
        Test(CheckABlockedLandingStopsTheRunUp, data);
        Test(CheckAHitInterruptsTheWallJump, data);
        Test(CheckAllFourPawsPushOffTheWall);
        Test(CheckTheHindLegsFoldSmoothlyDuringALedgeJump);
        Test(CheckAWolfLeapsClearOverALedgeUpToAPullUp);
        Test(CheckAWolfsPawsNeverSinkIntoALedgeItJumps);
        Test(CheckAWolfLeapsDownToAPlayerBelowALedge, data);
        Test(CheckAShotMeetsAWolfAsHighAsItsLeapCarriesIt, data);
        Test(CheckAWolfGoesRoundALedgeTooTallForIt, data);
        Test(CheckAWolfTriesOnceAtAPlayerOutOfItsReachThenPatrols, data);
    }

    private static void CheckAWolfJumpsUpToAPlayerOnALedgeAPersonCanClimb(GameData data) {
        var world = NightWorld(data);
        var surface = InstallSurface(world);
        foreach (var (height, kind) in new[] { (.67f, WolfJumpKind.Up), (1.56f, WolfJumpKind.WallUp), (1.80f, WolfJumpKind.WallUp) }) {
            surface.Height = height;
            world.Player = surface.Edge + Vector2.Right * 3;
            var wolf = PlaceWolf(world, new Wolf { Pos = surface.Edge - Vector2.Right * 2.5f });
            var (jumps, _) = RunWolf(world, wolf, surface.Edge, 8,
                () => wolf.Jump == null && Mathf.Abs(world.WalkingHeight(wolf.Pos) - height) < .01f);
            Require(jumps.SequenceEqual([kind]) && Mathf.Abs(world.WalkingHeight(wolf.Pos) - height) < .01f,
                $"a wolf must get onto a {height:F2} m ledge with one {kind}, made [{string.Join(", ", jumps)}]");
            RemoveWolves(world, w => w == wolf);
        }
    }

    private static void CheckAWolfRunsUpToAWallJump(GameData data) {
        foreach (var (start, obstacle) in new[] { (6f, 0f), (.85f, 0f), (.85f, 1.3f), (.85f, 3.4f) }) {
            var world = NightWorld(data);
            var wall = InstallSurface(world);
            wall.Height = 1.84f;
            if (obstacle > 0) world.WalkingSurfaces.Add(new FlatSurface(wall.Edge - Vector2.Right * (4 + obstacle)) { Height = .8f });
            world.Player = wall.Edge + Vector2.Right * 3;
            var wolf = PlaceWolf(world, new Wolf { Pos = wall.Edge - Vector2.Right * start, Target = world.Me.Id });
            if (start < 1 && obstacle == 0) {
                RunWolf(world, wolf, wall.Edge, 2, () => wolf.Jump?.RunUp == WolfRunUp.BackingUp);
                string saved = world.Serialize();
                RemoveWolves(world, w => w == wolf);
                world.Deserialize(saved);
                wolf = world.Wolves.Single();
                Require(wolf.Jump?.RunUp == WolfRunUp.BackingUp, "a loaded wolf must resume backing up for the same wall");
            }
            float furthest = start;
            RunWolf(world, wolf, wall.Edge, 10, () => {
                furthest = Math.Max(furthest, wall.Edge.X - wolf.Pos.X);
                return wolf.Jump is { RunUp: WolfRunUp.None };
            });
            Require(wolf.Jump != null, "the wolf never left the ground for the wall");
            var jump = wolf.Jump!;
            Require(jump.Kind == WolfJumpKind.WallUp && jump.Valid, "the wolf must start a valid wall jump");
            var k = jump.Timing;
            float gap = jump.At(k.Takeoff).DistanceTo(jump.Edge);
            if (obstacle > 0) Require(furthest < obstacle, "the wolf backed across a second ledge for its run-up");
            if (obstacle == 1.3f) {
                Require(furthest < 1.3f && gap < 1.3f, "the wolf must jump short when a ledge cuts off its run-up");
            } else {
                Require(furthest > 3 && gap > 1.4f, $"the wolf ran from {furthest:F2} m and lifted off {gap:F2} m from the wall");
                Require(jump.At(k.Takeoff).DistanceTo(jump.From) > .2f &&
                    jump.At(k.Takeoff).DistanceTo(jump.At(k.ForePlant)) > .9f,
                    "the final stride must carry straight into a forward leap before the forepaws catch");
            }
            RunWolf(world, wolf, wall.Edge, 4, () => wolf.Jump == null);
            Require(Math.Abs(world.WalkingHeight(wolf.Pos) - wall.Height) < .01f, "the wolf must land on the wall it ran at");
        }
    }

    private static void CheckAWolfJumpsBeforeBitingAcrossALedge(GameData data) {
        foreach (float pastLip in new[] { .10f, 1.1f }) {
            var world = NightWorld(data);
            var wall = InstallSurface(world);
            wall.Height = 1.8f;
            world.Player = wall.Edge + Vector2.Right * pastLip;
            var wolf = PlaceWolf(world, new Wolf { Pos = wall.Edge - Vector2.Right * .99f, Target = world.Me.Id });
            Require(!world.WolfSnap.Commit(wolf, Vector2.Zero, throat: false), "the wolf must not commit a snap through the wall");
            var preyOnTop = world.Player;
            world.Player = wall.Edge - Vector2.Right * .01f;
            Require(world.WolfSnap.Commit(wolf, Vector2.Zero, throat: false), "the wolf must be able to snap on its own side");
            world.Player = preyOnTop;
            world.WolfSnap.Tick(wolf, WolfSnap.Windup + WolfSnap.Flight);
            Require(world.Health == 100 && wolf.Pos.X < wall.Edge.X,
                "the snap must stop below the ledge when the player crosses the lip during windup");
            RunWolf(world, wolf, wall.Edge, 3, () => wolf.Jump != null);
            Require(world.Health == 100 && wolf.Jump?.Kind == WolfJumpKind.WallUp,
                "a wolf within biting distance below the player must jump the ledge first");
        }
    }

    private static void CheckAnObliqueWallJumpPlantsEachPawOnTheFace(GameData data) {
        var model = new WolfModel();
        try {
            foreach (int angle in new[] { -85, -45, 45, 85 }) {
                var world = NightWorld(data);
                var wall = InstallSurface(world);
                wall.Height = 1.8f;
                var way = Vector2.Right.Rotated(Mathf.DegToRad(angle));
                world.Player = wall.Edge + way * 3;
                var wolf = PlaceWolf(world, new Wolf { Pos = wall.Edge - way * 3, Target = world.Me.Id });
                RunWolf(world, wolf, wall.Edge, 2, () => wolf.Jump != null);
                Require(wolf.Jump?.Kind == WolfJumpKind.WallUp, "the wolf must jump the wall it approaches diagonally");
                var jump = wolf.Jump!;
                if (Math.Abs(angle) == 85) Require(jump.Forward.X > .95f,
                    "a wolf running almost parallel to the wall must turn toward the face to push with all four paws");
                var planted = new int[4];
                for (float t = jump.Timing.ForePlant; t < jump.Timing.KickTo; t += .003f) {
                    WolfJumpPoses.Show(model, jump, t, 1);
                    for (int leg = 0; leg < 4; leg++) {
                        var toe = model.SolePoint(leg, WolfModel.ToePoint);
                        var at = jump.At(t) + jump.Forward * toe.Z + jump.Forward.Orthogonal() * toe.X;
                        if (Math.Abs(at.X - wall.Edge.X) < .012f) planted[leg]++;
                    }
                }
                Require(planted.All(count => count >= 8),
                    $"all four toes must stay on the diagonal approach's wall, got {string.Join(", ", planted)} samples");
            }
        } finally { model.Root.Free(); }
    }

    private static void CheckAWolfCanLeapFromASlope(GameData data) {
        var world = NightWorld(data);
        var wall = InstallSurface(world);
        wall.Height = 1.32f;
        world.WalkingSurfaces.Add(new FlatSurface(wall.Edge - Vector2.Right * 4) { Height = 1.2f, Slope = -.30f });
        world.Player = wall.Edge + Vector2.Right * 3;
        var wolf = PlaceWolf(world, new Wolf { Pos = wall.Edge - Vector2.Right * 3, Target = world.Me.Id });
        var (jumps, _) = RunWolf(world, wolf, wall.Edge, 5, () => wolf.Jump == null && wolf.Pos.X > wall.Edge.X);
        Require(jumps.SequenceEqual([WolfJumpKind.WallUp]) && wolf.Pos.X > wall.Edge.X,
            "a wolf running downhill at a tall wall must finish its jump on top");
    }

    private static void CheckABlockedLandingStopsTheRunUp(GameData data) {
        var world = NightWorld(data);
        var wall = InstallSurface(world);
        wall.Height = 1.8f;
        world.Player = wall.Edge + Vector2.Right * 3;
        var wolf = PlaceWolf(world, new Wolf { Pos = wall.Edge - Vector2.Right * .85f, Target = world.Me.Id });
        RunWolf(world, wolf, wall.Edge, 2, () => wolf.Jump?.RunUp == WolfRunUp.BackingUp);
        Require(wolf.Jump != null, "the wolf must back up before its landing is blocked");
        var jump = wolf.Jump!;
        world.Add(ThingKind.Furnace, jump.To);
        RunWolf(world, wolf, wall.Edge, 5, () => wolf.Jump != jump || jump.RunUp == WolfRunUp.None);
        Require(wolf.Jump != jump && wolf.Pos.X < wall.Edge.X, "the wolf must abandon a run-up if a building blocks its landing");
    }

    private static void CheckAHitInterruptsTheWallJump(GameData data) {
        var world = NightWorld(data);
        var wall = InstallSurface(world);
        wall.Height = 1.8f;
        world.Player = wall.Edge + Vector2.Right * 2;
        var wolf = PlaceWolf(world, new Wolf { Pos = wall.Edge - Vector2.Right * 3, Target = world.Me.Id });
        RunWolf(world, wolf, wall.Edge, 3, () => wolf.Jump is WolfJump j && j.Progress >= j.Timing.ForePlant);
        Require(wolf.Jump != null, "the wolf must be on the wall when struck");
        world.Strike(wolf, 1);
        Require(wolf.Jump == null && wolf.Stagger > 0, "a surviving wolf must react to the hit where it was struck");
    }

    private static void CheckAllFourPawsPushOffTheWall() {
        var model = new WolfModel();
        try {
            foreach (var (height, gapAtStart) in new[] { (1.31f, .75f), (1.31f, 2.05f), (1.56f, 2.05f),
                (SurfaceCrossing.TallestClimb, .75f), (SurfaceCrossing.TallestClimb, 2.05f) }) {
                var jump = new WolfJump {
                    Kind = WolfJumpKind.WallUp,
                    From = Vector2.Zero,
                    Edge = new(gapAtStart, 0),
                    To = new(gapAtStart + .75f, 0),
                    ToHeight = height
                };
                var k = jump.Timing;
                float frame = 1 / (60 * k.Seconds);
                float push = jump.HeightAt(k.KickTo) - jump.HeightAt(k.KickTo - frame);
                float released = jump.HeightAt(k.KickTo + frame) - jump.HeightAt(k.KickTo);
                Require(push > 0 && Math.Abs(released - push) < .012f,
                    $"a {height:F2} m wall kick rose {push:F3} m in the frame before release and {released:F3} m after it");
                var lastPush = new int[4];
                bool passedOtherPaw = false;
                for (int leg = 0; leg < 4; leg++) {
                    float shortest = float.MaxValue, planted = 0, extension = 0;
                    float highest = float.MinValue, lowest = float.MaxValue;
                    for (int sample = 0; sample * frame / 2 < k.Contact - k.Takeoff; sample++) {
                        float t = k.Takeoff + sample * frame / 2;
                        WolfJumpPoses.Show(model, jump, t, 1);
                        float wall = (jump.Edge - jump.At(t)).Dot(jump.Forward);
                        if (leg == 0 && jump.HeightAt(t) + model.Bite.Y < height)
                            Require(model.Bite.Z <= wall, $"the muzzle crossed the {height:F2} m face before clearing the lip at {t:P0}");
                        var pad = model.SolePoint(leg, WolfModel.ToePoint);
                        float gap = wall - pad.Z;
                        float up = jump.HeightAt(t) + pad.Y;
                        if (Math.Abs(gap) > .012f || Math.Abs(up - planted) > .012f) {
                            shortest = float.MaxValue;
                            planted = up;
                        }
                        if (Math.Abs(gap) > .012f) continue;
                        var shoulderOrHip = WolfModel.FromLegTop(model.Shown, leg, Vector3.Zero);
                        if (leg < 2 && up < height && t <= k.KickTo) {
                            var chest = WolfModel.FromLegTop(model.Shown, 0, WolfShape.Brisket - WolfShape.Pivot(0));
                            Require(wall - chest.Z > .15f, $"the wolf left only {wall - chest.Z:F2} m of chest clearance at {t:P1} during paw {leg} on a {height:F2} m wall");
                            float stroke = pad.Y - shoulderOrHip.Y;
                            highest = Math.Max(highest, stroke);
                            lowest = Math.Min(lowest, stroke);
                            if (leg == 1 && t >= k.KickFrom) {
                                var other = model.SolePoint(0, WolfModel.ToePoint);
                                if (wall - other.Z > .06f && other.Y > pad.Y + .08f) passedOtherPaw = true;
                            }
                        }
                        float reach = shoulderOrHip.DistanceTo(model.Paw(leg));
                        shortest = Math.Min(shortest, reach);
                        extension = Math.Max(extension, reach - shortest);
                        if (reach - shortest > .09f) lastPush[leg] = sample;
                    }
                    if (leg < 2) Require(highest > -.055f && lowest < -.14f,
                        $"forepaw {leg} must plant near shoulder height and push down past it, reached {highest:F2} to {lowest:F2} m on a {height:F2} m wall");
                    Require(extension > .09f, $"paw {leg} extended just {extension:F3} m against its foothold on a {height:F2} m wall");
                }
                Require(passedOtherPaw, "the recovering forepaw must swing clear and pass the forepaw still pushing on the wall");
                Require(Math.Min(lastPush[2], lastPush[3]) - Math.Max(lastPush[0], lastPush[1]) >= 5,
                    "the hind paws must finish the wall push after the forepaws");
                Require(Math.Abs(lastPush[0] - lastPush[1]) >= 2 && Math.Abs(lastPush[2] - lastPush[3]) >= 2,
                    $"each pair must leave the wall in stride, finished at samples {string.Join(", ", lastPush)}");
            }
        } finally { model.Root.Free(); }
    }

    private static void CheckTheHindLegsFoldSmoothlyDuringALedgeJump() {
        var model = new WolfModel();
        const float dt = 1f / 60;
        try {
            foreach (var (kind, height) in new[] { (WolfJumpKind.Up, .67f), (WolfJumpKind.Up, SurfaceCrossing.MuscleUpFrom),
                (WolfJumpKind.WallUp, 1.56f), (WolfJumpKind.WallUp, SurfaceCrossing.TallestClimb),
                (WolfJumpKind.Down, -SurfaceCrossing.DeepestDrop), (WolfJumpKind.FallsShort, 2.10f) }) {
                var jump = new WolfJump {
                    Kind = kind,
                    From = Vector2.Zero,
                    Edge = new(kind == WolfJumpKind.WallUp ? 2.05f : .75f, 0),
                    To = new(kind == WolfJumpKind.WallUp ? 2.8f : kind == WolfJumpKind.Down ? 1.75f : 1.5f, 0),
                    ToHeight = height
                };
                var k = jump.Timing;
                for (float seconds = 0; seconds < k.Seconds; seconds += dt) {
                    float t = seconds / k.Seconds;
                    var before = model.Shown;
                    WolfJumpPoses.Show(model, jump, t, dt);
                    if (t < k.Takeoff || t > k.Landed) continue;
                    for (int leg = 2; leg < 4; leg++) {
                        var a = before.Leg(leg);
                        var b = model.Shown.Leg(leg);
                        float turn = Math.Max(Math.Abs(a.Upper - b.Upper), Math.Max(Math.Abs(a.Middle - b.Middle),
                            Math.Max(Math.Abs(a.Lower - b.Lower), Math.Abs(a.Paw - b.Paw))));
                        Require(turn < 45, $"hind leg {leg} snapped {turn:F0} degrees in one frame {t:P0} into a {height:F2} m jump");
                    }
                }
            }
        } finally { model.Root.Free(); }
    }

    private static void CheckAWolfLeapsClearOverALedgeUpToAPullUp() {
        foreach (float height in new[] { .40f, .67f, 1.00f, SurfaceCrossing.MuscleUpFrom }) {
            var (closest, leg, at) = ClosestPaw(new WolfJump {
                Kind = WolfJumpKind.Up,
                From = Vector2.Zero,
                Edge = new(.75f, 0),
                To = new(1.5f, 0),
                ToHeight = height
            }, face: .05f);
            Require(closest >= -.01f, $"a wolf must leap a {height:F2} m ledge without a paw touching its face or lip, " +
                $"paw {leg} came {-closest:F2} m below its top {at:P0} into the jump");
        }
    }

    private static void CheckAWolfsPawsNeverSinkIntoALedgeItJumps() {
        foreach (var (kind, height) in new[] { (WolfJumpKind.WallUp, 1.31f), (WolfJumpKind.WallUp, 1.56f),
            (WolfJumpKind.WallUp, SurfaceCrossing.TallestClimb),
            (WolfJumpKind.Down, -1.00f), (WolfJumpKind.Down, -2.20f) }) {
            var (closest, leg, at) = ClosestPaw(new WolfJump {
                Kind = kind,
                From = Vector2.Zero,
                Edge = new(kind == WolfJumpKind.WallUp ? 2.05f : .75f, 0),
                To = new(kind == WolfJumpKind.WallUp ? 2.8f : 1.75f, 0),
                ToHeight = height
            }, face: 0);
            Require(closest >= -.01f, $"a wolf's paws must stay out of a {height:F2} m ledge it jumps, paw {leg} sank " +
                $"{-closest:F2} m into it {at:P0} into the jump");
        }
    }

    private static void CheckAWolfLeapsDownToAPlayerBelowALedge(GameData data) {
        var world = NightWorld(data);
        var surface = InstallSurface(world);
        surface.Height = 2.20f;
        world.Player = surface.Edge - Vector2.Right * 3;
        var wolf = PlaceWolf(world, new Wolf { Pos = surface.Edge + Vector2.Right * 2.5f });
        var (jumps, _) = RunWolf(world, wolf, surface.Edge, 8, () => wolf.Jump == null && wolf.Pos.X < surface.Edge.X);
        Require(jumps.SequenceEqual([WolfJumpKind.Down]) && wolf.Pos.X < surface.Edge.X,
            $"a wolf must leap down a 2.20 m ledge once to reach its player, made [{string.Join(", ", jumps)}]");
    }

    private static void CheckAShotMeetsAWolfAsHighAsItsLeapCarriesIt(GameData data) {
        var (world, gun) = ShotgunSteps.Armed(data);
        var surface = InstallSurface(world);
        surface.Height = 2.20f;
        world.Player = surface.Edge - Vector2.Right * 4;
        var wolf = PlaceWolf(world, new Wolf { Pos = surface.Edge + Vector2.Right * 2.5f });
        // Out past the lip, high over the low ground.
        RunWolf(world, wolf, surface.Edge, 8, () => wolf.Jump is { Kind: WolfJumpKind.Down } jump
            && wolf.Pos.X < surface.Edge.X - .15f && jump.HeightAt(jump.Progress) > 1.8f);
        Require(wolf.Jump is { Kind: WolfJumpKind.Down }, "the wolf must be in the air over the low ground");
        float height = wolf.Jump!.HeightAt(wolf.Jump.Progress);
        var (way, pitch) = world.Shotguns.AimAt(wolf.Pos, height + .45f);
        world.Shotguns.Shoot(way, pitch, gun);
        Require(!world.Wolves.Contains(wolf) || wolf.Health < data.WolfHealth,
            $"a shot at the wolf where it is drawn, {height:F2} m up in its leap, must meet it");
    }

    private static void CheckAWolfGoesRoundALedgeTooTallForIt(GameData data) {
        var world = NightWorld(data);
        var edge = Terrain.Spawn + new Vector2(5, 3);
        world.WalkingSurfaces.Add(new RampPlatform(edge));
        world.Player = edge + Vector2.Right * 1.5f;
        var wolf = PlaceWolf(world, new Wolf { Pos = edge - Vector2.Right * 1.5f });
        var (jumps, along) = RunWolf(world, wolf, edge, 15, () => wolf.Jump == null && world.WalkingHeight(wolf.Pos) > 1.9f);
        Require(world.WalkingHeight(wolf.Pos) > 1.9f && along > 4.4f && !jumps.Contains(WolfJumpKind.FallsShort),
            $"a wolf must go along a 2.10 m face to where it can get up, went {along:F2} m along, made [{string.Join(", ", jumps)}]");
    }

    private static void CheckAWolfTriesOnceAtAPlayerOutOfItsReachThenPatrols(GameData data) {
        var world = NightWorld(data);
        var surface = InstallSurface(world);
        surface.Height = 2.10f;
        world.Player = surface.Edge + Vector2.Right * 3;
        int player = world.Me.Id;
        var wolf = PlaceWolf(world, new Wolf { Pos = surface.Edge - Vector2.Right * 2.5f });
        var (jumps, _) = RunWolf(world, wolf, surface.Edge, 10, () => wolf.Jump == null && wolf.Target == 0);
        Require(jumps.SequenceEqual([WolfJumpKind.FallsShort]) && wolf.Target == 0 && wolf.Mode == WolfMode.Patrol &&
            wolf.Shunned.Contains(player) && wolf.Pos.X < surface.Edge.X,
            $"a wolf must try once at a player on a 2.10 m ledge, then patrol away from them, made [{string.Join(", ", jumps)}], " +
            $"target {wolf.Target}, mode {wolf.Mode}, at {wolf.Pos - surface.Edge}");
        var gaveUpAt = wolf.Pos;
        RunWolf(world, wolf, surface.Edge, 6, () => wolf.Pos.DistanceTo(gaveUpAt) > 2);
        Require(wolf.Pos.DistanceTo(gaveUpAt) > 2 && wolf.Target == 0,
            $"the wolf must walk off on its patrol after giving up, moved {wolf.Pos.DistanceTo(gaveUpAt):F2} m, target {wolf.Target}");
    }
}
