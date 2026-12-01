using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static SurfaceCrossingSteps;
using static WorldSteps;

public static class SurfaceCrossingChecks {
    public static void Run(GameData data) {
        Test(CheckWalkersCrossRaisedPlatforms, data);
        Test(CheckWalkersCrossRecessedFloors, data);
        Test(CheckADropRollTravelsBeyondItsLanding, data);
        Test(CheckWalkersStandOnTheBuildingThatOwnsTheSurface, data);
        Test(CheckAWorkerClimbsAnUnfamiliarPlatform, data);
        Test(CheckAWorkerTakesTheLowWayAroundATallEdge, data);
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

    private static void CheckADropRollTravelsBeyondItsLanding(GameData data) {
        var world = EmptyWorld(data);
        var surface = InstallSurface(world);
        surface.Height = 1.60f;
        surface.LowerProbeReach = 2.10f;
        var (travel, runout, drewPastProbe) = RollOffPlatform(world, surface);
        Require(travel > 1, $"the drawn body must travel over a metre while turning over, moved {travel:F2} m");
        Require(runout > 2.10f, $"the released walker must finish more than 2.10 m past the edge, reached {runout:F2} m");
        Require(drewPastProbe, "the roll must still be drawn past the surface's nearby probe range");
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
        var worker = AddWorker(world, edge - Vector2.Right * 1.3f);
        var destination = edge + Vector2.Right * 1.35f;
        float detour = 0;
        Vector2? entry = null;
        for (int frame = 0; frame < 900; frame++) {
            detour = Mathf.Max(detour, worker.Pos.Y - edge.Y);
            if (entry == null && worker.Pos.X >= edge.X) entry = worker.Pos - edge;
            if (world.Walk(worker, destination, 1 / 60f, reach: .13f, exact: true)) break;
        }
        Require(detour > 4.3f && worker.Pos.DistanceTo(destination) < .13f,
            $"a worker must take the lower approach around a ledge above their reach, detoured {detour:F2} m, " +
            $"first step onto it at {entry}, ended at {worker.Pos - edge}");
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
