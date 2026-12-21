using ChopChopMeow;
using Godot;
using static SetupSteps;
using static WorldSteps;

internal static class HeavyCarrySteps {
    /// <summary>Places a cast Steel beam directly for checking the carry without an Industrial coke furnace.</summary>
    internal static (World World, Thing Beam, Worker First, Worker Second) BeamAndWorkers(GameData data) {
        var world = EmptyWorld(data);
        var at = new Vector2(12, 12);
        world.Player = at;
        var beam = world.Add(ThingKind.SteelBeam, at, 1);
        var first = AddWorker(world, at + Vector2.Left * 2);
        var second = AddWorker(world, at + Vector2.Right * 2);
        return (world, beam, first, second);
    }
}
