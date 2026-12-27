using System;
using ChopChopMeow;
using Godot;
using static Checks;
using static WorldSteps;

internal static class SawingStationSteps {
    /// <summary>Center of the visible bark or boards in the model, measured in the frame's own axes.</summary>
    internal static Vector3? WoodOnFrame(SawingStationProp frame, bool boards) {
        Aabb? bounds = null;
        foreach (var part in ModelSteps.AllMeshes(frame.Root)) {
            var size = part.Mesh!.GetAabb().Size;
            if (boards ? !size.IsEqualApprox(new Vector3(.15f, .06f, 1)) : size.Y < 2.7f) continue;
            var pose = part.Transform;
            bool visible = part.Visible;
            for (var parent = part.GetParent<Node3D>(); parent != frame.Root; parent = parent.GetParent<Node3D>()) {
                visible &= parent.Visible;
                pose = parent.Transform * pose;
            }
            if (!visible) continue;
            var box = pose * part.Mesh!.GetAabb();
            bounds = bounds?.Merge(box) ?? box;
        }
        return bounds?.GetCenter();
    }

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
        world.MovePlayer(from.MoveToward(at, world.PlayerSpeed * TickSeconds) - from, TickSeconds, at);
    }

    internal static float WalkPlayerTo(World world, Vector2 at, float reach = .035f) => Advance(world, 8, () => {
        WalkPlayer(world, at);
        return world.Player.DistanceSquaredTo(at) < reach * reach;
    });
}
