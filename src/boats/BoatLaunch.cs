using Godot;

namespace ChopChopMeow;

/// <summary>The course from the end of the slip, around the end of the Pier, into one dock along its side.</summary>
internal sealed class BoatLaunch {
    private const float SlowSeconds = 1.2f;
    private readonly Curve2D course = new() { BakeInterval = .08f };
    private readonly float length;
    private readonly Rect2[] hullWater;
    private readonly Rect2 bounds;
    internal float ReachSquared => bounds.Position.Abs().Max(bounds.End.Abs()).LengthSquared();
    internal float Seconds => length / PierSite.SlipSpeed + SlowSeconds / 2;

    internal BoatLaunch(Vector2 dock) {
        var slip = PierSite.Shed + Vector2.Down * PierSite.LaunchDistance;
        // A boat heading for a dock nearer the shore passes outside the boats at the docks further out.
        float end = PierSite.Finger.End.Y, straight = end + 2.9f;
        float lane = dock.Y + Boats.BerthSpacing < end ? dock.X + 2.1f : dock.X;
        var turn = new Vector2((slip.X + lane) / 2, end + 5.6f);
        float radius = (lane - slip.X) / 2;
        course.AddPoint(slip, Vector2.Zero, Vector2.Down * 3);
        // The hull runs straight along the finger to its end before it turns round it.
        if (end > slip.Y) course.AddPoint(new(slip.X, end), Vector2.Up * 2, Vector2.Down * 2.4f);
        course.AddPoint(turn, Vector2.Left * radius, Vector2.Right * radius);
        course.AddPoint(new(lane, straight), Vector2.Down, Vector2.Up);
        if (lane != dock.X) course.AddPoint(new(lane, dock.Y + 3.85f), Vector2.Down, Vector2.Up);
        course.AddPoint(dock, Vector2.Down * Mathf.Min(1.3f, (straight - dock.Y) / 2), Vector2.Zero);
        length = course.GetBakedLength();
        // Each metre of the course keeps the water swept by the whole hull, including its final berth.
        hullWater = new Rect2[Mathf.CeilToInt(length)];
        for (int i = 0; i < hullWater.Length; i++) {
            var area = new Rect2(course.SampleBaked(i, cubic: true), Vector2.Zero);
            for (int j = 0; j <= 8; j++) {
                var pose = course.SampleBakedWithRotation(Mathf.Min(length, i + j / 8f), cubic: true);
                foreach (var corner in BoatHullPlan.Corners) area = area.Expand(pose * corner);
            }
            // The extra hand's breadth covers the bend between samples.
            hullWater[i] = area.Grow(.08f);
            bounds = i == 0 ? hullWater[i] : bounds.Merge(hullWater[i]);
        }
    }

    internal bool CrossesDeck(Transform2D intoPier) {
        if (!PierSite.OverlapsBoatObstacles(intoPier * bounds)) return false;
        foreach (var water in hullWater)
            if (PierSite.OverlapsBoatObstacles(intoPier * water)) return true;
        return false;
    }

    internal bool CrossesCourse(Transform2D intoPier, Transform2D back, BoatLaunch other) {
        if (!other.bounds.Intersects(intoPier * bounds)) return false;
        foreach (var water in hullWater) {
            var at = intoPier * water;
            if (!other.bounds.Intersects(at)) continue;
            foreach (var nearby in other.hullWater)
                if (nearby.Intersects(at) && water.Intersects(back * nearby)) return true;
        }
        return false;
    }

    internal Transform2D Pose(float left) {
        float remaining = left < SlowSeconds ? PierSite.SlipSpeed * left * left / (2 * SlowSeconds) : PierSite.SlipSpeed * (left - SlowSeconds / 2);
        return course.SampleBakedWithRotation(Mathf.Clamp(length - remaining, 0, length), cubic: true);
    }
}
