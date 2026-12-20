using ChopChopMeow;
using Godot;
using static Checks;

internal static class MountainStairsSteps {
    internal static readonly Vector2 Foot = new(136, 83);
    internal const float FirstHeading = 15 * MountainStairSegment.Turn;
    internal const float SecondHeading = 14 * MountainStairSegment.Turn;
    internal static readonly Vector2 FirstTop = new(131.050f, 78.050f);
    internal static readonly Vector2 SecondTop = new(124.988f, 74.550f);

    internal static Thing Mark(World world, Vector2 at, float rotation) {
        string? block = world.Construction.PlacementBlock(ThingKind.MountainStairs, world.Construction.Snap(ThingKind.MountainStairs, at), rotation: rotation);
        Require(block == null, $"the plan should fit at {at}: {block}");
        var site = world.Construction.Build(ThingKind.MountainStairs, at, rotation);
        Require(site != null, $"the plan should mark rock from {at} at {rotation} radians");
        return site;
    }

    internal static void Carve(World world, Thing site) {
        for (int i = 0; i < 60 && site.MountainStairStage == MountainStairStage.Marked; i++) world.Gather(site, .2f);
        world.ResetGather();
        Require(site.MountainStairStage == MountainStairStage.Carved, "the pickaxe should leave carved rock ready for steps");
    }

    internal static void WalkPlayerTo(World world, Vector2 at) {
        const float dt = 1 / 60f;
        for (int i = 0; i < 450 && world.Player.DistanceSquaredTo(at) > .012f; i++) {
            world.MovePlayer((at - world.Player).LimitLength(world.PlayerSpeed * dt), dt);
            Require(world.CanStand(world.Player), "every player step should stay on open ground");
        }
        Require(world.Player.DistanceTo(at) < .12f, $"the player should reach {at}, stopped at {world.Player}");
    }

    internal static void WalkLoadedWorkerTo(World world, Worker worker, Vector2 at) {
        for (int i = 0; i < 900 && !world.Walk(worker, at, 1 / 60f, reach: .14f); i++) {
            Require(world.CanStand(worker.Pos), "the loaded worker should stay on the stairs and landings");
            Require(worker.SurfaceCrossing.Crossing?.NeedsHands != true, "the loaded worker should never need a hand on the rock");
        }
        Require(worker.Pos.DistanceTo(at) < .14f, $"the worker should reach {at}, stopped at {worker.Pos}, {worker.Status}");
    }
}
