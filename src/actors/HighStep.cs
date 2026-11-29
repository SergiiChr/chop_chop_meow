using System;
using Godot;

namespace ChopChopMeow;

/// <summary>A single high lip across the direction of travel, with the walking height on each side.</summary>
internal readonly record struct HighStep(Vector2 Edge, float FromHeight, float ToHeight) {
    internal const float Approach = 1.38f;
    private const float FootReach = .90f, Rise = .32f, CrossingSpeed = 1.20f;

    /// <summary>Finds an abrupt change within a stride along the unit direction of travel.</summary>
    internal static bool TryFind(World world, Vector2 at, Vector2 direction, float floor, out HighStep step, float reach = FootReach) {
        step = default;
        float before = world.WalkingHeight(at - direction * reach, floor);
        float after = world.WalkingHeight(at + direction * reach, floor);
        if (Math.Abs(after - before) < Rise) return false;
        // Bracket the lip to within three millimetres. A slope or series of short treads can change just as much
        // over the whole stride, but will have little height difference left in the final interval.
        var (lo, hi) = Halfway(world, at, direction, floor, before, after, reach, 10);
        var near = at + direction * lo;
        var far = at + direction * hi;
        before = world.WalkingHeight(near, floor);
        after = world.WalkingHeight(far, floor);
        if (Math.Abs(after - before) < Rise || !world.GroundOpen(near) || !world.GroundOpen(far)) return false;
        step = new HighStep((near + far) / 2, before, after);
        return true;
    }

    /// <summary>Finds the uphill normal to the face from its crossing points on either side of a boot.</summary>
    internal Vector2 Normal(World world, Vector2 uphill, float floor) {
        // Nearly parallel travel can put the next crossing for one boot several metres down the edge.
        // Probe across the travel line instead when that boot cannot reach it.
        var normal = FaceNormal(world, uphill, floor);
        if (normal == Vector2.Zero) normal = FaceNormal(world, uphill.Orthogonal(), floor);
        if (normal == Vector2.Zero) return uphill;
        return normal.Dot(uphill) < 0 ? -normal : normal;
    }

    private Vector2 FaceNormal(World world, Vector2 direction, float floor) {
        var aside = direction.Orthogonal() * ActorAnimation.LegSide;
        return TryFind(world, Edge + aside, direction, floor, out var left) &&
            TryFind(world, Edge - aside, direction, floor, out var right)
            ? (left.Edge - right.Edge).Orthogonal().Normalized() : Vector2.Zero;
    }

    /// <summary>Brackets the halfway height along a stride over a single lip or a flight of stairs.</summary>
    internal static (float Lo, float Hi) Halfway(World world, Vector2 at, Vector2 direction, float floor, float before, float after, float reach, int iterations) {
        float lo = -reach, hi = reach;
        float middleHeight = (before + after) / 2;
        for (int i = 0; i < iterations; i++) {
            float middle = (lo + hi) / 2;
            float h = world.WalkingHeight(at + direction * middle, floor);
            if (after > before ? h > middleHeight : h < middleHeight) hi = middle;
            else lo = middle;
        }
        return (lo, hi);
    }

    /// <summary>Lets a person slow down to plant a boot on a ledge, then regain their walking or running pace.</summary>
    internal static Vector2 Advance(World world, Vector2 from, Vector2 to, float seconds) {
        var delta = to - from;
        if (seconds <= 0 || delta.LengthSquared() <= CrossingSpeed * CrossingSpeed * seconds * seconds) return to;
        float floor = world.WalkingHeight(from, out bool nearSteps);
        if (!nearSteps) return to;
        float distance = delta.Length();
        var direction = delta / distance;
        // Reach crossing speed before the first boot lifts. On departure the trailing boot clears before accelerating.
        if (!TryFind(world, from, direction, floor, out var step, Approach)) return to;
        float gap = Math.Abs((step.Edge - from).Dot(direction));
        float stride = Mathf.Lerp(CrossingSpeed * seconds, distance, Mathf.SmoothStep(FootReach, Approach, gap));
        return from + direction * stride;
    }
}
