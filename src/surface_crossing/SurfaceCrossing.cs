using Godot;

namespace ChopChopMeow;

/// <summary>The ledge, its two supports, and the movement used to get across it.</summary>
internal readonly record struct SurfaceCrossing(Vector2 Edge, Vector2 Up, Vector2 Start, Vector2 End,
    float FromHeight, float ToHeight, SurfaceCrossingTier Tier) {
    internal const float ApproachReach = 1.08f;
    internal const string HandsFullText = "Can't climb with your hands full.";
    /// <summary>The highest ledge a person climbs, the deepest they drop and where the pull-up starts, which wolves share.</summary>
    internal const float TallestClimb = 1.84f, DeepestDrop = 2.40f, MuscleUpFrom = 1.30f;
    private const float FromFace = .004f, FlatTolerance = .012f;

    internal float StartHeight { get; private init; }
    internal float EndHeight { get; private init; }
    internal bool Sloping { get; private init; }

    internal int ClimbingHands => Tier switch {
        SurfaceCrossingTier.HandStep => 1,
        SurfaceCrossingTier.LegOver or SurfaceCrossingTier.MuscleUp => 2,
        _ => 0
    };

    /// <summary>Whether a hand takes weight on a surface, which a barrel held in both arms rules out.</summary>
    internal bool NeedsHands => ClimbingHands > 0 || Tier == SurfaceCrossingTier.HandLanding;

    /// <summary>The ledges a person carrying this load can cross.</summary>
    internal static LedgeRule LedgesFor(Inventory load) => Barrel.In(load) != null ? LedgeRule.HandsFull : LedgeRule.Person;

    internal bool StowsProps => Tier is SurfaceCrossingTier.LegOver or SurfaceCrossingTier.MuscleUp or SurfaceCrossingTier.HandLanding;

    private readonly record struct Timing(float Approach, float Departure, float Seconds);

    private Timing Pace => Tier switch {
        SurfaceCrossingTier.StepUp => new(.52f, .54f, .44f),
        SurfaceCrossingTier.PushStep => new(.72f, .73f, .70f),
        SurfaceCrossingTier.HandStep => new(.84f, .84f, 1.03f),
        SurfaceCrossingTier.LegOver => new(.83f, .84f, 1.55f),
        SurfaceCrossingTier.MuscleUp => new(.82f, .86f, 1.95f),
        SurfaceCrossingTier.StepDown => new(.56f, .58f, .50f),
        SurfaceCrossingTier.HopDown => new(.69f, .91f, .78f),
        SurfaceCrossingTier.JumpDown => new(.73f, 1.13f, 1.00f),
        _ => new(.76f, 1.35f, 1.46f)
    };

    internal float Seconds => Pace.Seconds;
    internal float PhaseAt(Vector2 at) => (at - Start).Dot(End - Start) / Start.DistanceSquaredTo(End);

    internal bool CarriesPast(Vector2 at) {
        float phase = PhaseAt(at);
        return phase is > 0 and < 1 && at.DistanceSquaredTo(Start.Lerp(End, phase)) < .0004f;
    }

    private static SurfaceCrossingTier TierFor(float rise) => rise switch {
        > MuscleUpFrom => SurfaceCrossingTier.MuscleUp,
        > .85f => SurfaceCrossingTier.LegOver,
        > .50f => SurfaceCrossingTier.HandStep,
        > .26f => SurfaceCrossingTier.PushStep,
        > 0 => SurfaceCrossingTier.StepUp,
        >= -.38f => SurfaceCrossingTier.StepDown,
        >= -.80f => SurfaceCrossingTier.HopDown,
        >= -1.25f => SurfaceCrossingTier.JumpDown,
        _ => SurfaceCrossingTier.HandLanding
    };

    internal static SurfaceCrossing Plan(World world, SurfaceLip lip, Vector2 direction) {
        var tier = TierFor(lip.ToHeight - lip.FromHeight);
        var crossing = new SurfaceCrossing(lip.Edge, lip.Uphill(world, direction), default, default,
            lip.FromHeight, lip.ToHeight, tier);
        var pace = crossing.Pace;
        return crossing.WithSupports(world, lip.Edge - direction * pace.Approach, lip.Edge + direction * pace.Departure);
    }

    /// <summary>Reads the approach and landing elevations separately from the heights at the face.</summary>
    internal SurfaceCrossing WithSupports(World world, Vector2 start, Vector2 end) {
        float startHeight = world.WalkingHeight(start), endHeight = world.WalkingHeight(end);
        var side = Up.Orthogonal() * .20f;
        bool sloping = Mathf.Abs(startHeight - FromHeight) > FlatTolerance || Mathf.Abs(endHeight - ToHeight) > FlatTolerance ||
            Mathf.Abs(world.WalkingHeight(start.Lerp(Edge, .5f)) - FromHeight) > FlatTolerance ||
            Mathf.Abs(world.WalkingHeight(end.Lerp(Edge, .5f)) - ToHeight) > FlatTolerance ||
            SideSlope(world, start, side, startHeight) || SideSlope(world, end, side, endHeight);
        return this with { Start = start, End = end, StartHeight = startHeight, EndHeight = endHeight, Sloping = sloping };
    }

    private static bool SideSlope(World world, Vector2 at, Vector2 side, float height) =>
        Mathf.Abs(world.WalkingHeight(at + side, height) - height) is > FlatTolerance and < .09f ||
        Mathf.Abs(world.WalkingHeight(at - side, height) - height) is > FlatTolerance and < .09f;

    /// <summary>Fits the same ledge to a crossing streamed by the walker or server.</summary>
    internal static SurfaceCrossing? Observe(World world, CrossingRange range) {
        var delta = range.End - range.Start;
        var direction = delta.Normalized();
        if (!SurfaceLip.TryFind(world, range.Start, direction, 0, delta.Length(), out var lip)) return null;
        var plan = Plan(world, lip, direction).WithSupports(world, range.Start, range.End);
        return plan.Reachable(world) ? plan : null;
    }

    internal bool Reachable(World world) {
        float rise = ToHeight - FromHeight;
        if (!CrossableHeight(rise)) return false;
        if (ClimbingHands > 0) {
            var side = Up.Orthogonal();
            int palms = (Handhold(world, side).HasValue ? 1 : 0) + (Handhold(world, -side).HasValue ? 1 : 0);
            if (palms < ClimbingHands) return false;
        }
        if (Tier == SurfaceCrossingTier.HandLanding) {
            var side = (End - Start).Normalized().Orthogonal();
            if (LandingPalm(world, side) == null && LandingPalm(world, -side) == null) return false;
        }
        if (!StillSupported(world)) return false;
        for (int i = 1; i < 8; i++)
            if (!world.CanStand(Start.Lerp(End, i / 8f))) return false;

        // The supports may slope, but a separate lip needs a separate crossing.
        var way = (End - Start).Normalized();
        return !SurfaceLip.HasSharpChange(world, Start, Edge - way * FromFace) &&
            !SurfaceLip.HasSharpChange(world, Edge + way * FromFace, End);
    }

    /// <summary>Finds a fixed palm mark on the upper surface, reaching closer to the centre on a narrow ledge.</summary>
    internal Vector3? Handhold(World world, Vector2 side) {
        for (float width = .285f; width > .13f; width -= .075f) {
            var point = Edge + side * width + Up * .09f;
            if (!world.CanStand(point)) continue;
            float height = world.WalkingHeight(point);
            if (Mathf.Abs(height - ToHeight) < .045f ||
                Sloping && OnSameSurface(world, Edge + Up * .09f, point))
                return new Vector3(point.X, height + .01f, point.Y);
        }
        return null;
    }

    /// <summary>Finds a palm plant on the lower landing surface, beside the path and clear of the ledge.</summary>
    internal Vector3? LandingPalm(World world, Vector2 side) {
        var beside = End - (End - Start).Normalized() * .18f;
        for (float width = .34f; width > .17f; width -= .075f) {
            var point = beside + side * width;
            if (!world.CanStand(point)) continue;
            float height = world.WalkingHeight(point);
            if (Mathf.Abs(height - ToHeight) < .045f || Sloping && OnSameSurface(world, End, point))
                return new Vector3(point.X, height + .012f, point.Y);
        }
        return null;
    }

    /// <summary>Rejects a sharp height change that a person cannot cross when tracing a walking route.</summary>
    internal static bool RouteOpen(World world, Vector2 from, Vector2 to, LedgeRule ledges) {
        float here = world.WalkingHeight(from, out bool near);
        if (!near || Mathf.Abs(world.WalkingHeight(to) - here) < .32f) return true;
        var delta = to - from;
        var direction = delta.Normalized();
        if (!SurfaceLip.TryFind(world, from, direction, 0, delta.Length(), out var lip)) return true;
        if (ledges == LedgeRule.Wolf) return WolfJumps.Fits(world, lip, direction);
        var plan = Plan(world, lip, direction);
        if (plan.Tier is SurfaceCrossingTier.StepUp or SurfaceCrossingTier.StepDown) return true;
        return !(ledges == LedgeRule.HandsFull && plan.NeedsHands) && plan.Reachable(world);
    }

    private static bool CrossableHeight(float rise) => rise is >= -DeepestDrop and <= TallestClimb;

    internal bool StillSupported(World world) => Supports(world, Start, StartHeight) && Supports(world, End, EndHeight);

    private static bool OnSameSurface(World world, Vector2 from, Vector2 to) =>
        world.GroundOpen(from) && !SurfaceLip.HasSharpChange(world, from, to);

    private static bool Supports(World world, Vector2 at, float height) =>
        world.CanStand(at) && Mathf.Abs(world.WalkingHeight(at) - height) < .09f;
}
