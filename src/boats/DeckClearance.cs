using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Stops the entire boat plan against solid Pier decking and lets a hull already overlapping sail back out.</summary>
internal static class DeckClearance {
    // Roundoff at a touching rail is not a scrape. Each substep checks every deck piece separately.
    private const float Contact = .0001f, MaxTravel = .07f;

    internal static bool Allows(Thing pier, Vector2 at, float heading, Vector2 next, Vector2 forward, bool onOwnSlip = false) {
        var bounds = PierSite.BoatObstacleBounds.Grow(BoatHullPlan.Reach + MaxTravel);
        at = (at - pier.Pos).Rotated(-pier.Rotation);
        next = (next - pier.Pos).Rotated(-pier.Rotation);
        if (!bounds.HasPoint(at) && !bounds.HasPoint(next)) return true;
        heading -= pier.Rotation;
        float turn = Mathf.AngleDifference(heading, forward.Angle() - pier.Rotation);
        int steps = Math.Max(1, Mathf.CeilToInt((at.DistanceTo(next) + Mathf.Abs(turn) * BoatHullPlan.Reach) / MaxTravel));
        Span<Vector2> hull = stackalloc Vector2[BoatHullPlan.Corners.Length];
        var parts = PierSite.BoatObstacles;
        // A built hull starts above its own cradle. Only that initial outward leg may run over the cradle timbers.
        if (onOwnSlip && at.Y < PierSite.SlipFoot + BoatHullPlan.Reach && next.Y >= at.Y)
            parts = parts[..PierSite.SlipObstacleStart];
        Span<float> previous = stackalloc float[parts.Length];
        for (int step = 0; step <= steps; step++) {
            float phase = (float)step / steps;
            var center = at.Lerp(next, phase);
            var along = Vector2.FromAngle(heading + turn * phase);
            var side = along.Orthogonal();
            var corners = BoatHullPlan.Corners;
            for (int i = 0; i < hull.Length; i++) hull[i] = center + along * corners[i].X + side * corners[i].Y;
            var hullBounds = new Rect2(hull[0], Vector2.Zero);
            foreach (var point in hull[1..]) hullBounds = hullBounds.Expand(point);
            for (int i = 0; i < parts.Length; i++) {
                float depth = hullBounds.Intersects(parts[i]) ? Penetration(hull, parts[i], hullBounds) : 0;
                if (step > 0 && depth > previous[i] + Contact) return false;
                previous[i] = depth;
            }
        }
        return true;
    }

    /// <summary>The shortest distance to separate these two outlines, or zero if their faces pass clear.</summary>
    private static float Penetration(ReadOnlySpan<Vector2> hull, Rect2 deck, Rect2 bounds) {
        float depth = Mathf.Min(Mathf.Min(bounds.End.X - deck.Position.X, deck.End.X - bounds.Position.X),
            Mathf.Min(bounds.End.Y - deck.Position.Y, deck.End.Y - bounds.Position.Y));
        var center = deck.GetCenter();
        var half = deck.Size / 2;
        var previous = hull[^1];
        foreach (var point in hull) {
            var normal = (point - previous).Orthogonal().Normalized();
            previous = point;
            float deckCenter = center.Dot(normal), radius = half.Dot(normal.Abs());
            float low = float.PositiveInfinity, high = float.NegativeInfinity;
            foreach (var corner in hull) {
                float dot = corner.Dot(normal);
                low = Math.Min(low, dot);
                high = Math.Max(high, dot);
            }
            depth = Math.Min(depth, Math.Min(high - (deckCenter - radius), deckCenter + radius - low));
            if (depth <= 0) return 0;
        }
        return depth;
    }
}
