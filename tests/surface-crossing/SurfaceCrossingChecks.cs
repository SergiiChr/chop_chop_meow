using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static SurfaceCrossingSteps;
using static WalkingSurfaceSteps;
using static WorldSteps;

public static class SurfaceCrossingChecks {
    public static void Run(GameData data) {
        Test(CheckWalkersCrossRaisedPlatforms, data);
        Test(CheckWalkersCrossRecessedFloors, data);
        Test(CheckHandLandingPlantsAPalmAndLowersTheTrailingKnee, data);
        Test(CheckHandLandingKeepsTheKneesFromPoppingSideways, data);
        Test(CheckAnObserverDrawsTheClimbWhereTheReportHasIt, data);
        Test(CheckAClimberIsWhereTheirBodyIsDrawn, data);
        Test(CheckWalkersCrossALipThatMeetsASlope, data);
        Test(CheckWalkersStandOnTheBuildingThatOwnsTheSurface, data);
        Test(CheckAWorkerClimbsAnUnfamiliarPlatform, data);
        Test(CheckAWorkerTakesTheLowWayAroundATallEdge, data);
        Test(CheckAPlayerCarryingABarrelStopsAtLedgesThatNeedHands, data);
        Test(CheckAWorkerCarryingABarrelWalksRoundLedgesThatNeedHands, data);
        Test(CheckLedgesDoNotCarryWalkersThroughBlockedGround, data);
    }

    private static void CheckWalkersCrossRaisedPlatforms(GameData data) {
        var world = EmptyWorld(data);
        var surface = InstallSurface(world);
        foreach (var (rise, tier) in AscentHeights) {
            surface.Height = rise;
            Cross(world, surface, towardSurface: true, rise, tier);
        }
        foreach (var (drop, tier) in DescentHeights) {
            surface.Height = drop;
            Cross(world, surface, towardSurface: false, -drop, tier);
        }
    }

    private static void CheckWalkersCrossRecessedFloors(GameData data) {
        var world = EmptyWorld(data);
        var surface = InstallSurface(world);
        foreach (var (drop, tier) in DescentHeights) {
            surface.Height = -drop;
            Cross(world, surface, towardSurface: true, -drop, tier);
        }
        foreach (var (rise, tier) in AscentHeights) {
            surface.Height = -rise;
            Cross(world, surface, towardSurface: false, rise, tier);
        }
    }

    private static void CheckHandLandingPlantsAPalmAndLowersTheTrailingKnee(GameData data) {
        var world = EmptyWorld(data);
        var surface = InstallSurface(world);
        surface.Height = 1.60f;
        var (bracedFrames, runout, _) = HandLandOffPlatform(world, surface);
        Require(bracedFrames >= 4, $"the hand and leading boot must hold while the trailing knee is low, held {bracedFrames} frames");
        Require(runout is > .4f and < 1.60f && Mathf.Abs(world.WalkingHeight(world.Player)) < .02f,
            $"releasing the keys must recover in the landing area, ended {runout:F2} m past the edge");
    }

    private static void CheckHandLandingKeepsTheKneesFromPoppingSideways(GameData data) {
        foreach (bool movingOn in new[] { false, true }) {
            var world = EmptyWorld(data);
            var surface = InstallSurface(world);
            surface.Height = 1.60f;
            var (_, _, sideStep) = HandLandOffPlatform(world, surface, movingOn);
            Require(sideStep < .040f, $"a landing knee must not jump sideways in one frame, moved {sideStep:F3} m");
        }
    }

    private static void CheckAnObserverDrawsTheClimbWhereTheReportHasIt(GameData data) {
        const float dt = 1 / 60f;
        var world = EmptyWorld(data);
        var surface = InstallSurface(world);
        surface.Height = 1.5f;
        var start = surface.Edge - Vector2.Right * .82f;
        var end = surface.Edge + Vector2.Right * .86f;
        var feet = new SurfaceStep();
        float yaw = ActorAnimation.Yaw(Vector2.Right, 0);
        var gait = ActorAnimation.PoseAt(ActorAction.Jog, .2f, true);
        var crossing = SurfaceCrossing.Observe(world, new CrossingRange(start, end));
        Require(crossing?.Tier == SurfaceCrossingTier.MuscleUp, "the report must fit a muscle-up over the 1.5 m ledge");
        foreach (float phase in new[] { .25f, .5f, .75f }) {
            // The streamed position still glides behind the walker's own.
            feet.Stand(world, gait, start.Lerp(end, phase * .5f), yaw, dt, report: new CrossingRange(start, end, phase: phase));
            var (at, height) = crossing!.Value.BodyAt(world, phase, 0);
            Require(feet.Crossing && feet.Place.DistanceTo(at) < .001f && Mathf.Abs(feet.Height - height) < .001f,
                $"at {phase:F2} the observer must draw the climber where the report has their body, drew them {feet.Place.DistanceTo(at):F3} m away and {feet.Height - height:F3} m up");
        }
    }

    private static void CheckAClimberIsWhereTheirBodyIsDrawn(GameData data) {
        const float dt = 1 / 60f;
        // A pull-up straight at a wall, which hangs at the face and then goes over quickly, and a hand step taken at an angle, which shifts sideways.
        foreach (var (height, degrees, off) in new[] { (1.5f, 0f, .3f), (.67f, 35f, .2f) }) {
            var world = EmptyWorld(data);
            var surface = InstallSurface(world);
            surface.Height = height;
            var way = Vector2.Right.Rotated(Mathf.DegToRad(degrees));
            world.Player = surface.Edge - way * 1.3f;
            var feet = new SurfaceStep();
            float yaw = ActorAnimation.Yaw(way, 0), furthest = 0;
            bool crossed = false;
            for (int frame = 0; frame < 240 && (world.Player - surface.Edge).Dot(way) < 1.2f; frame++) {
                world.MovePlayer(way * (world.PlayerSpeed * dt), dt);
                var motion = world.Me.SurfaceCrossing;
                feet.Stand(world, new Pose(), world.Player, yaw, dt, motion: motion);
                if (motion.Crossing is not SurfaceCrossing crossing) continue;
                crossed = true;
                var (at, lift) = crossing.BodyAt(world, motion.Phase, motion.TravelOn);
                Require(world.Player.DistanceTo(at) < .001f && feet.Place.DistanceTo(world.Player) < .001f,
                    $"at {motion.Phase:F2} the game must have the climber where their body is drawn, {world.Player.DistanceTo(at):F3} m off");
                Require(Mathf.Abs(world.Footing.Of(world.Me) - feet.Height) < .001f && Mathf.Abs(feet.Height - lift) < .001f,
                    $"at {motion.Phase:F2} the game must have the climber's feet as high as they are drawn, {world.Footing.Of(world.Me) - feet.Height:F3} m off");
                furthest = Mathf.Max(furthest, world.Player.DistanceTo(crossing.Start.Lerp(crossing.End, motion.Phase)));
            }
            Require(crossed && furthest > off, $"the climb over {height:F2} m must follow the keyed body rather than an even walk, came {furthest:F2} m from it");
        }
    }

    private static void CheckWalkersCrossALipThatMeetsASlope(GameData data) {
        const float dt = 1 / 60f;
        var world = EmptyWorld(data);
        var surface = InstallSurface(world);
        surface.Height = .67f;
        surface.Slope = .20f;
        foreach (bool uphill in new[] { true, false }) {
            float direction = uphill ? 1 : -1;
            world.Player = surface.Edge - direction * Vector2.Right * 1.45f;
            var expected = uphill ? SurfaceCrossingTier.HandStep : SurfaceCrossingTier.HopDown;
            SurfaceCrossingTier? used = null;
            var feet = new SurfaceStep();
            float yaw = ActorAnimation.Yaw(Vector2.Right * direction, 0);
            float previous = world.WalkingHeight(world.Player), largest = 0;
            for (int frame = 0; frame < 160 && (world.Player.X - surface.Edge.X) * direction < 1.2f; frame++) {
                world.MovePlayer(Vector2.Right * (direction * world.PlayerSpeed * dt), dt);
                var motion = world.Me.SurfaceCrossing;
                used ??= motion.Crossing?.Tier;
                feet.Stand(world, new Pose(), world.Player, yaw, dt, motion: motion);
                largest = Mathf.Max(largest, Mathf.Abs(feet.Height - previous));
                previous = feet.Height;
            }
            Require(used == expected && (world.Player.X - surface.Edge.X) * direction >= 1.2f,
                $"the walker must {expected} across the .67 m lip even when the upper surface slopes");
            Require(largest < .13f && Mathf.Abs(feet.Height - world.WalkingHeight(world.Player)) < .08f,
                $"the body must meet the slope without a height pop, biggest frame jump {largest:F3} m");
        }
    }

    private static void CheckWalkersStandOnTheBuildingThatOwnsTheSurface(GameData data) {
        var world = EmptyWorld(data);
        var surface = InstallSurface(world);
        surface.Height = .67f;
        var bench = world.Add(ThingKind.Bench, surface.Edge + Vector2.Right * 1.6f);
        surface.Owner = bench;
        Require(world.CanStand(bench.Pos) && Mathf.IsEqualApprox(world.WalkingHeight(bench.Pos), .67f),
            "a solid building must not block its own raised platform");
        var obstacle = world.Add(ThingKind.Bench, bench.Pos + Vector2.Down * 2);
        Require(!world.CanStand(obstacle.Pos), "another solid building on the platform must still block the walker");
        Cross(world, surface, towardSurface: true, .67f, SurfaceCrossingTier.HandStep);
    }

    private static void CheckAWorkerClimbsAnUnfamiliarPlatform(GameData data) {
        var world = EmptyWorld(data);
        var surface = InstallSurface(world);
        surface.Height = 1.08f;
        var worker = AddWorker(world, surface.Edge - Vector2.Right * 1.35f);
        var destination = surface.Edge + Vector2.Right * 1.35f;
        SurfaceCrossingTier? used = null;
        for (int frame = 0; frame < 240; frame++) {
            if (world.Walk(worker, destination, 1 / 60f, reach: .08f, exact: true)) break;
            used ??= worker.SurfaceCrossing.Crossing?.Tier;
        }
        Require(used == SurfaceCrossingTier.LegOver && worker.Pos.DistanceTo(destination) < .08f,
            "a worker walking to a job must put a leg over a tall ledge and reach the platform");
    }

    private static void CheckAWorkerTakesTheLowWayAroundATallEdge(GameData data) {
        var world = EmptyWorld(data);
        var edge = Terrain.Spawn + new Vector2(5, 3);
        world.WalkingSurfaces.Add(new RampPlatform(edge));
        float detour = WorkerDetourOntoRamp(world, edge, AddWorker(world, edge - Vector2.Right * 1.3f));
        Require(detour > 4.3f, $"a worker must take the lower approach around a ledge above their reach, detoured {detour:F2} m");
    }

    private static void CheckAPlayerCarryingABarrelStopsAtLedgesThatNeedHands(GameData data) {
        var world = EmptyWorld(data);
        var told = Told(world);
        var surface = InstallSurface(world);
        Give(world, Barrel.Item);
        foreach (var (height, towardSurface) in new[] { (.67f, true), (1.08f, true), (1.56f, true), (1.60f, false) }) {
            surface.Height = height;
            told.Clear();
            float past = PushIntoLedge(world, surface, towardSurface);
            Require(past < 0 && world.Me.SurfaceCrossing.Crossing == null,
                $"a player hugging a barrel must stop before a {height:F2} m ledge that needs a hand, ended {past:F2} m past it");
            Require(told.Count(m => m == SurfaceCrossing.HandsFullText) == 1,
                $"the player must be told once why the {height:F2} m ledge stops them, heard: {string.Join(" | ", told)}");
        }
        surface.Height = .40f;
        Require(PushIntoLedge(world, surface, towardSurface: true) > 0,
            "a player hugging a barrel must still push up a ledge that needs no hand");
    }

    private static void CheckAWorkerCarryingABarrelWalksRoundLedgesThatNeedHands(GameData data) {
        var world = EmptyWorld(data);
        var edge = Terrain.Spawn + new Vector2(5, 3);
        world.WalkingSurfaces.Add(new RampPlatform(edge) { Top = 1.08f });
        float free = WorkerDetourOntoRamp(world, edge, AddWorker(world, edge - Vector2.Right * 1.3f));
        Require(free < 1, $"a worker with free hands must climb the 1.08 m face where they meet it, detoured {free:F2} m");
        var carrier = AddWorker(world, edge - Vector2.Right * 1.3f);
        carrier.Bag.Add(Barrel.Item, 1);
        float loaded = WorkerDetourOntoRamp(world, edge, carrier);
        Require(loaded > 6, $"a worker hugging a barrel must walk round to where the face needs no hand, detoured {loaded:F2} m");
    }

    private static void CheckLedgesDoNotCarryWalkersThroughBlockedGround(GameData data) {
        var world = EmptyWorld(data);
        var surface = InstallSurface(world);
        surface.Height = 1.56f;
        // A bench on the far side overlaps the edge, leaving nowhere to plant on this path.
        world.Add(ThingKind.Bench, surface.Edge + Vector2.Right * .05f);
        world.Player = surface.Edge - Vector2.Right * 1.6f;
        for (int i = 0; i < 180; i++) world.MovePlayer(Vector2.Right * data.WalkSpeed / 60, 1 / 60f);
        Require(world.Player.X < surface.Edge.X, "the walker must not pass the ledge when its other side is blocked");
    }
}
