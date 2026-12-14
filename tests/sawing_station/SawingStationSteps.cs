using System;
using ChopChopMeow;
using Godot;
using static Checks;
using static WorldSteps;

internal static class SawingStationSteps {
    internal const float TickSeconds = .05f;

    internal static Thing PlaceSawingStation(World world, Vector2 at, float rotation = 0) {
        world.SawingStation.Preview = true;
        world.Player = at + Vector2.Left * 3;
        var station = world.Construction.Build(ThingKind.SawingStation, at, rotation);
        Require(station != null, $"the plan should place on dry open ground at {at}");
        return station!;
    }

    internal static float DeliverLog(World world, Thing station, Thing log, bool withPlayer) {
        var from = log.Pos;
        Require(world.HeavyCarry.Start(log, station.Pos, withPlayer, station), "a pair should accept the Log delivery");
        float carried = 0;
        float elapsed = Advance(world, 35, () => {
            if (log.HeavyCarried) carried = Math.Max(carried, from.DistanceTo(log.Pos));
            return world.Find(log.Id) == null;
        });
        Require(carried > .2f && station.Sawing.LogWood == log.Remaining,
            "the full-size Log should travel in both carriers' hands before being mounted");
        return elapsed;
    }

    internal static float Advance(World world, float limit, Func<bool> done) {
        int steps = 0;
        while (steps * TickSeconds < limit) {
            if (done()) return steps * TickSeconds;
            SafeTick(world, TickSeconds, TickSeconds);
            steps++;
        }
        Require(done(), "the sawing step should finish within the allotted game seconds");
        return steps * TickSeconds;
    }

    internal static void WalkPlayer(World world, Vector2 at) {
        var from = world.Player;
        world.MovePlayer(from.MoveToward(at, World.WorkerSpeed * TickSeconds) - from, TickSeconds, at);
    }

    internal static float WalkPlayerTo(World world, Vector2 at, float reach = .035f) => Advance(world, 8, () => {
        WalkPlayer(world, at);
        return world.Player.DistanceSquaredTo(at) < reach * reach;
    });
}
