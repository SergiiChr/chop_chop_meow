using System;
using ChopChopMeow;
using static Checks;

internal static class CaveDenSteps {
    public static World ReachChase(GameData data) {
        var world = new World(data, generate: false);
        world.BeginCaveDenReview(1);
        var den = world.CaveDen!;
        world.MovePlayer(den.Inward * (CaveDenEncounter.Mouth - CaveLayout.ChaseDistance - den.PlayerAt + .12f));
        world.Tick(.1f);
        Require(den.Stage == CaveDenStage.Chase, "movement should bring the wolf out of the den");
        return world;
    }

    public static void Advance(World world, float seconds) {
        for (int i = 0; i < seconds * 60; i++) world.Tick(1 / 60f);
    }

    public static void AdvanceUntil(World world, Func<bool> reached, float seconds) {
        for (int i = 0; !reached() && i < seconds * 60; i++) world.Tick(1 / 60f);
        Require(reached(), $"the encounter should reach the expected phase, got {world.CaveDen!.Stage}");
    }
}
