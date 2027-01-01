using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

internal readonly record struct CarryPose(Vector2 At, float Angle);

/// <summary>Searches positions and turns for the two carriers and the entire load between them.</summary>
internal sealed class HeavyCarryRoute(CarryClearance clearance, CarryPose start, Vector2 destination, float? destinationAngle = null) {
    private const float Grid = .8f, Turn = Mathf.Pi / 4;
    private const int SearchLimit = 4096;
    private static readonly Vector2I[] Steps = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(1, 1), new(1, -1), new(-1, 1), new(-1, -1)];
    private readonly record struct Node(Vector2I Tile, int Heading);
    private readonly PriorityQueue<Node, float> open = new();
    private readonly Dictionary<Node, (Node Previous, float Distance)> visited = new();
    private readonly HashSet<Node> closed = new();

    internal WalkSearch.Result Begin(List<CarryPose> route) {
        if (Finish(start, route)) { route.Reverse(); return WalkSearch.Result.Found; }
        var origin = new Node(Vector2I.Zero, 0);
        visited.Add(origin, (origin, 0));
        open.Enqueue(origin, 0);
        return WalkSearch.Result.Searching;
    }

    internal WalkSearch.Result Continue(List<CarryPose> route, int budget) {
        while (budget-- > 0 && open.TryDequeue(out var here, out _)) {
            if (!closed.Add(here)) continue;
            var from = Pose(here);
            if (from.At.DistanceSquaredTo(destination) < Grid * Grid * 2 && Finish(from, route)) {
                for (var step = here; step.Tile != Vector2I.Zero || step.Heading != 0; step = visited[step].Previous) route.Add(Pose(step));
                route.Reverse();
                return WalkSearch.Result.Found;
            }
            if (closed.Count >= SearchLimit) return WalkSearch.Result.Blocked;
            foreach (var step in Steps) Offer(here, new Node(here.Tile + step, here.Heading), from, ((Vector2)step).Length() * Grid);
            Offer(here, new Node(here.Tile, (here.Heading + 1) % 8), from, clearance.Load.CarrierDistance * Turn);
            Offer(here, new Node(here.Tile, (here.Heading + 7) % 8), from, clearance.Load.CarrierDistance * Turn);
        }
        return open.Count == 0 ? WalkSearch.Result.Blocked : WalkSearch.Result.Searching;
    }

    private CarryPose End(CarryPose startPose) {
        if (destinationAngle is not float angle) return startPose with { At = destination };
        float turn = Mathf.AngleDifference(startPose.Angle, angle);
        if (Mathf.Abs(turn) > Mathf.Pi / 2) turn -= Mathf.Sign(turn) * Mathf.Pi;
        return new CarryPose(destination, startPose.Angle + turn);
    }

    private bool Finish(CarryPose from, List<CarryPose> route) {
        var end = End(from);
        if (destinationAngle == null && from.At.DistanceSquaredTo(destination) < .001f ||
            destinationAngle != null && Travel(clearance.Load, from, end) < .001f) return true;
        if (clearance.Between(from, end)) { route.Add(end); return true; }
        if (destinationAngle == null) return false;
        var across = new CarryPose(destination, from.Angle);
        if (clearance.Between(from, across) && clearance.Between(across, end)) {
            if (Mathf.Abs(Mathf.AngleDifference(across.Angle, end.Angle)) > .001f) route.Add(end);
            if (from.At.DistanceSquaredTo(across.At) >= .000001f) route.Add(across);
            return true;
        }
        var turned = new CarryPose(from.At, end.Angle);
        if (!clearance.Between(from, turned) || !clearance.Between(turned, end)) return false;
        route.Add(end);
        route.Add(turned);
        return true;
    }

    private CarryPose Pose(Node node) => new(start.At + (Vector2)node.Tile * Grid, start.Angle + node.Heading * Turn);

    private void Offer(Node from, Node next, CarryPose pose, float distance) {
        if (closed.Contains(next)) return;
        distance += visited[from].Distance;
        if (visited.TryGetValue(next, out var before) && before.Distance <= distance) return;
        var there = Pose(next);
        if (!clearance.Between(pose, there)) return;
        visited[next] = (from, distance);
        open.Enqueue(next, distance + there.At.DistanceTo(destination));
    }

    internal static float Travel(HeavyLoad load, CarryPose from, CarryPose to) =>
        from.At.DistanceTo(to.At) + MathF.Abs(Mathf.AngleDifference(from.Angle, to.Angle)) * load.CarrierDistance;

    internal static CarryPose Between(CarryPose from, CarryPose to, float fraction) =>
        new(from.At.Lerp(to.At, fraction), Mathf.Wrap(Mathf.LerpAngle(from.Angle, to.Angle, fraction), -Mathf.Pi, Mathf.Pi));
}
