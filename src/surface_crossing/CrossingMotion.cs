using Godot;

namespace ChopChopMeow;

/// <summary>Finishes a crossing once the walker commits, even if the original movement input stops.</summary>
internal struct CrossingMotion {
    internal SurfaceCrossing? Crossing { get; private set; }
    internal float Phase { get; private set; }
    /// <summary>How much a hand landing carries on into the next stride, from 0 to 1 (<see cref="SurfaceCrossing.BodyAt"/>).</summary>
    internal float TravelOn { get; private set; }
    internal bool Blocked { get; private set; }
    /// <summary>Whether the walker stopped at a ledge that needs a hand while both arms hold a barrel.</summary>
    internal bool HandsFull { get; private set; }
    internal bool MovingOn { get; private set; }
    private bool finishedLanding;
    internal readonly bool? LandingMovement =>
        finishedLanding || Crossing?.Tier == SurfaceCrossingTier.HandLanding ? MovingOn : null;

    internal Vector2 Advance(World world, Vector2 from, Vector2 to, float seconds, LedgeRule ledges, Vector2? goal = null,
        bool? movingOn = null) {
        Blocked = HandsFull = finishedLanding = false;
        if (seconds <= 0) return to;
        if (Crossing is SurfaceCrossing active) {
            MovingOn = active.Tier == SurfaceCrossingTier.HandLanding && (movingOn ?? (to != from));
            if (from.DistanceSquaredTo(active.BodyAt(world, Phase, TravelOn).At) < .01f &&
                active.StillSupported(world) && Continue(world, active, seconds, out var next)) return next;
            this = default;
        }
        var delta = to - from;
        if (delta == Vector2.Zero) return to;
        world.WalkingHeight(from, out bool nearSteps);
        if (!nearSteps) return to;

        float distance = delta.Length();
        var way = delta / distance;
        if (!SurfaceLip.TryFind(world, from, way, 0, SurfaceCrossing.ApproachReach + distance, out var lip)) return to;
        if (goal is Vector2 destination && (destination - lip.Edge).Dot(way) <= 0) return to;
        var plan = SurfaceCrossing.Plan(world, lip, way);
        float lead = (plan.Start - from).Dot(way);
        if (lead >= distance) return to;
        if (lead < 0) plan = plan.WithSupports(world, from, plan.End);
        bool handsFull = ledges == LedgeRule.HandsFull && plan.NeedsHands;
        if (handsFull || !plan.Reachable(world)) {
            // A short step can still be walked on a narrow tread. Larger moves need room for a complete crossing.
            if (plan.Tier is SurfaceCrossingTier.StepUp or SurfaceCrossingTier.StepDown) return to;
            float before = (lip.Edge - from).Dot(way) - .015f;
            Blocked = before <= .002f;
            HandsFull = Blocked && handsFull;
            return before < distance ? from + way * (Blocked ? 0 : before) : to;
        }

        Crossing = plan;
        Phase = 0;
        MovingOn = plan.Tier == SurfaceCrossingTier.HandLanding &&
            (movingOn ?? (goal == null || (goal.Value - plan.End).Dot(way) > .15f));
        TravelOn = MovingOn ? 1 : 0;
        float time = seconds * (1 - Mathf.Max(0, lead) / distance);
        if (Continue(world, plan, time, out var at)) return at;
        this = default;
        return to;
    }

    /// <summary>Moves the walker on along the body's path through the crossing (<see cref="SurfaceCrossing.BodyAt"/>).</summary>
    private bool Continue(World world, SurfaceCrossing crossing, float seconds, out Vector2 next) {
        float from = Phase;
        Phase = Mathf.Min(1, Phase + seconds / crossing.Seconds);
        TravelOn = SurfaceCrossing.TravelOn(TravelOn, MovingOn, Phase - from);
        next = crossing.BodyAt(world, Phase, TravelOn).At;
        if (!world.CanStand(next)) return false;
        if (Phase >= 1) {
            bool continues = MovingOn;
            this = default;
            if (crossing.Tier == SurfaceCrossingTier.HandLanding) {
                finishedLanding = true;
                MovingOn = continues;
            }
        }
        return true;
    }
}
