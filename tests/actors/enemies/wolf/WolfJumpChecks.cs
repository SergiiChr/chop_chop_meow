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
        Test(CheckAllFourPawsPushOffTheWall);
        Test(CheckTheHindLegsFoldSmoothlyDuringALedgeJump);
        Test(CheckAWolfLeapsClearOverALedgeUpToAPullUp);
        Test(CheckAWolfsPawsNeverSinkIntoALedgeItJumps);
        Test(CheckAWolfLeapsDownToAPlayerBelowALedge, data);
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

    private static void CheckAllFourPawsPushOffTheWall() {
        var model = new WolfModel();
        try {
            foreach (float height in new[] { 1.31f, 1.56f, SurfaceCrossing.TallestClimb }) {
                var jump = new WolfJump {
                    Kind = WolfJumpKind.WallUp,
                    From = Vector2.Zero,
                    Edge = new(.75f, 0),
                    To = new(1.5f, 0),
                    ToHeight = height
                };
                var k = jump.Timing;
                float frame = 1 / (60 * k.Seconds);
                float push = jump.HeightAt(k.KickTo) - jump.HeightAt(k.KickTo - frame);
                float released = jump.HeightAt(k.KickTo + frame) - jump.HeightAt(k.KickTo);
                Require(push > 0 && Math.Abs(released - push) < .012f,
                    $"a {height:F2} m wall kick rose {push:F3} m in the frame before release and {released:F3} m after it");
                var lastPush = new int[4];
                for (int leg = 0; leg < 4; leg++) {
                    float shortest = float.MaxValue, planted = 0, extension = 0;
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
                        float reach = WolfModel.FromLegTop(model.Shown, leg, Vector3.Zero).DistanceTo(model.Paw(leg));
                        shortest = Math.Min(shortest, reach);
                        extension = Math.Max(extension, reach - shortest);
                        if (reach - shortest > .09f) lastPush[leg] = sample;
                    }
                    Require(extension > .09f, $"paw {leg} extended just {extension:F3} m against its foothold on a {height:F2} m wall");
                }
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
                    Edge = new(.75f, 0),
                    To = new(kind == WolfJumpKind.Down ? 1.75f : 1.5f, 0),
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
                Edge = new(.75f, 0),
                To = new(kind == WolfJumpKind.Down ? 1.75f : 1.5f, 0),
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
