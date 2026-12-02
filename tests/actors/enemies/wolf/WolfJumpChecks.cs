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
        foreach (var (kind, height) in new[] { (WolfJumpKind.WallUp, 1.56f), (WolfJumpKind.WallUp, SurfaceCrossing.TallestClimb),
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

    /// <summary>
    /// How far above the ground under it the lowest sole gets during <paramref name="jump"/>, counting the ledge's top as
    /// reaching <paramref name="face"/> metres out from its face, which paw that is and when, as a share of the jump.
    /// </summary>
    private static (float Gap, int Leg, float At) ClosestPaw(WolfJump jump, float face) {
        Span<Vector3> paws = stackalloc Vector3[4];
        (float Gap, int Leg, float At) closest = (float.MaxValue, 0, 0);
        for (float t = 0; t <= 1; t += .002f) {
            WolfJumpPoses.Body(jump, t, paws);
            float ground = jump.HeightAt(t), wall = (jump.Edge - jump.At(t)).Dot(jump.Forward);
            for (int leg = 0; leg < 4; leg++) {
                var paw = paws[leg];
                float under = paw.Z > wall - face == jump.ToHeight > jump.FromHeight ? Math.Max(jump.FromHeight, jump.ToHeight)
                    : Math.Min(jump.FromHeight, jump.ToHeight);
                float gap = ground + paw.Y - WolfShape.Sole - under;
                if (gap < closest.Gap) closest = (gap, leg, t);
            }
        }
        return closest;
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
