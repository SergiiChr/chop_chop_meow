using System;
using Godot;

namespace ChopChopMeow;

/// <summary>A sharp change between two walking surfaces along a line.</summary>
internal readonly record struct SurfaceLip(Vector2 Edge, float FromHeight, float ToHeight) {
    private const float MinRise = .09f, ProbeSpacing = .21f, TreadProbe = .30f, HeightTolerance = .045f;

    /// <summary>Finds the first isolated lip, leaving slopes and flights of shallow treads to the walking gait.</summary>
    internal static bool TryFind(World world, Vector2 at, Vector2 direction, float first, float last, out SurfaceLip lip) {
        lip = default;
        var before = at + direction * first;
        float lo = world.WalkingHeight(before);
        while (first < last) {
            first = Math.Min(first + ProbeSpacing, last);
            var after = at + direction * first;
            float hi = world.WalkingHeight(after);
            if (Mathf.Abs(hi - lo) >= MinRise && TryBracket(world, before, after, lo, hi, direction, out lip)) return true;
            before = after;
            lo = hi;
        }
        return false;
    }

    /// <summary>Checks one side of a crossing for another lip, without filtering short stair treads out.</summary>
    internal static bool HasSharpChange(World world, Vector2 from, Vector2 to) {
        const float spacing = ProbeSpacing / 2;
        int count = Mathf.CeilToInt(from.DistanceTo(to) / spacing);
        if (count == 0) return false;
        var before = from;
        float lo = world.WalkingHeight(before);
        for (int i = 1; i <= count; i++) {
            var after = from.Lerp(to, i / (float)count);
            float hi = world.WalkingHeight(after);
            if (Mathf.Abs(hi - lo) >= MinRise) {
                var (near, far) = Halfway(world, before, after, lo, hi, 8);
                if (Mathf.Abs(world.WalkingHeight(far) - world.WalkingHeight(near)) >= MinRise) return true;
            }
            before = after;
            lo = hi;
        }
        return false;
    }

    private static bool TryBracket(World world, Vector2 before, Vector2 after, float lo, float hi, Vector2 direction, out SurfaceLip lip) {
        var (near, far) = Halfway(world, before, after, lo, hi, 8);
        float from = world.WalkingHeight(near), to = world.WalkingHeight(far);
        var edge = (near + far) / 2;
        lip = new(edge, from, to);
        float rise = Mathf.Abs(to - from);
        if (rise < MinRise || !world.GroundOpen(near) || !world.GroundOpen(far)) return false;
        // A climb is still a climb when a slope meets it.
        if (rise > .50f) return true;
        var approach = edge - direction * TreadProbe;
        var departure = edge + direction * TreadProbe;
        float approachHeight = world.WalkingHeight(approach), departureHeight = world.WalkingHeight(departure);
        if (rise < .32f)
            return Mathf.Abs(approachHeight - from) < HeightTolerance && Mathf.Abs(departureHeight - to) < HeightTolerance;
        // A side approach to a flight can start above its first tread. Follow the treads if another small riser is close.
        int sign = Math.Sign(to - from);
        return !HasShallowRiser(world, approach, near, approachHeight, from, sign) &&
            !HasShallowRiser(world, far, departure, to, departureHeight, sign);
    }

    private static bool HasShallowRiser(World world, Vector2 a, Vector2 b, float before, float after, int sign) {
        if ((after - before) * sign < MinRise) return false;
        var (near, far) = Halfway(world, a, b, before, after, 8);
        return (world.WalkingHeight(far) - world.WalkingHeight(near)) * sign is >= MinRise and <= .26f;
    }

    /// <summary>Brackets where the walking surface passes halfway between two heights.</summary>
    internal static (Vector2 Near, Vector2 Far) Halfway(World world, Vector2 near, Vector2 far, float from, float to, int iterations,
        float? offEdge = null) {
        float middleHeight = (from + to) / 2;
        for (int i = 0; i < iterations; i++) {
            var middle = (near + far) / 2;
            float y = world.WalkingHeight(middle, offEdge);
            if (to > from ? y > middleHeight : y < middleHeight) far = middle;
            else near = middle;
        }
        return (near, far);
    }

    /// <summary>Finds the uphill normal by cutting across the face on either side of the crossing.</summary>
    internal Vector2 Uphill(World world, Vector2 direction) {
        var up = ToHeight > FromHeight ? direction : -direction;
        var normal = NormalAcross(world, direction);
        if (normal == Vector2.Zero) normal = NormalAcross(world, direction.Orthogonal());
        if (normal == Vector2.Zero) return up;
        return normal.Dot(up) < 0 ? -normal : normal;
    }

    private Vector2 NormalAcross(World world, Vector2 direction) {
        var aside = direction.Orthogonal() * .20f;
        return TryFind(world, Edge + aside, direction, -.52f, .52f, out var left) &&
            TryFind(world, Edge - aside, direction, -.52f, .52f, out var right)
            ? (left.Edge - right.Edge).Orthogonal().Normalized() : Vector2.Zero;
    }
}
