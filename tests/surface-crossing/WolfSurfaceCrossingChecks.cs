using ChopChopMeow;
using Godot;
using static Checks;
using static WorldSteps;

public static class WolfSurfaceCrossingChecks {
    public static void Run(GameData data) => Test(CheckAWolfDetoursWithoutTheClimbLimitsOfAPerson, data);

    private static void CheckAWolfDetoursWithoutTheClimbLimitsOfAPerson(GameData data) {
        var world = EmptyWorld(data);
        var surface = SurfaceCrossingSteps.InstallSurface(world);
        surface.Height = 2.10f;
        var start = surface.Edge - Vector2.Right * 2;
        var destination = surface.Edge + Vector2.Right * 2.10f;
        world.Add(ThingKind.Chest, start + Vector2.Right);
        var wolf = new Wolf { Pos = start };
        Require(world.CanStand(start) && !world.CanStand(start + Vector2.Right),
            "the chest must block the direct route without blocking the wolf's starting place");
        const float step = .16f;
        Require(world.Travel(wolf, destination, direct: 1, step: step),
            "a wolf must find a way around the chest without taking the crossing limits of a person");
        for (int i = 0; i < 90 && wolf.Pos.DistanceTo(destination) > .15f; i++)
            world.Travel(wolf, destination, step, step);
        Require(wolf.Pos.DistanceTo(destination) <= .15f,
            $"the wolf must reach the raised surface by the usual walking route, stopped at {wolf.Pos - surface.Edge}");
    }
}
