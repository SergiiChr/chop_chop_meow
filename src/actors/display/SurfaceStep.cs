using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Follows the walkable surface with the body and both boots, for steps of any shape or orientation.</summary>
internal struct SurfaceStep {
    internal bool Ready { get; private set; }
    internal float Height => height;
    internal float Yaw { get; private set; }
    /// <summary>
    /// Where the body is drawn over the ground: where the game has the walker, and partway through a crossing where its
    /// keyed path has their body, which the game has them at too.
    /// </summary>
    internal Vector2 Place { get; private set; }

    /// <summary>
    /// Where a walker's legs pace from, <paramref name="at"/> outside a crossing: partway through one, an even walk from
    /// one support to the other, which the gait and lean follow as they do on open ground while the body itself is drawn
    /// along its keyed path (<see cref="Place"/>).
    /// </summary>
    internal static Vector2 Paced(Vector2 at, CrossingMotion? motion, CrossingRange report) =>
        motion?.Crossing is SurfaceCrossing crossing ? crossing.Start.Lerp(crossing.End, motion.Value.Phase)
        : motion == null && report.Valid ? report.Start.Lerp(report.End, report.Phase) : at;
    internal bool Crossing { get; private set; }
    internal bool StowsProps { get; private set; }
    internal bool UsesOneHand { get; private set; }
    internal bool? LandingMovement { get; private set; }
    internal bool? HandStepBraceLeft => UsesOneHand ? braceLeft : null;
    private SurfaceCrossingPose crossingPose;
    private SurfaceCrossing? observed;
    private CrossingRange lastReport;
    private bool? braceLeft;
    private float toolClearance;
    internal readonly Pose CarryTool(Pose pose) => SurfaceCrossingPose.ClearTool(pose, toolClearance);
    internal bool? ChooseBraceHand(bool leftFree, bool rightFree) =>
        braceLeft ??= crossingPose.SingleBraceHand(leftFree, rightFree);

    internal Pose Brace(Pose pose, Transform3D root, bool leftFree, bool rightFree) {
        if (!Crossing) return pose;
        if (UsesOneHand && ChooseBraceHand(leftFree, rightFree) is bool left) {
            leftFree &= left;
            rightFree &= !left;
        }
        return crossingPose.Brace(pose, root, leftFree, rightFree);
    }
    internal void PlaceBoots(ActorRig rig) { if (Crossing) crossingPose.PlaceBoots(rig); }
    private float height, speed;
    private Vector2 previous, travel;

    internal Pose Stand(World world, Pose pose, Vector2 at, float yaw, float dt, bool keepFacing = false,
        CrossingMotion? motion = null, CrossingRange report = default) {
        Yaw = yaw;
        Place = at;
        bool wasCrossing = Crossing;
        Crossing = StowsProps = UsesOneHand = false; toolClearance = 0; LandingMovement = null;
        float floor = world.WalkingHeight(at, out bool nearSteps);
        var moved = at - previous;
        if (!nearSteps && motion?.Crossing == null && !report.Valid) {
            observed = null; lastReport = default; previous = at; height = floor; speed = 0; Ready = true;
            return pose;
        }
        var facing = new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw));
        bool relocated = !Ready || moved.LengthSquared() > 2.25f;
        if (relocated) {
            observed = null; lastReport = default; height = floor; speed = 0; travel = facing; Ready = true;
        } else if (moved.LengthSquared() > .000001f) travel = moved.Normalized();
        else if (travel == Vector2.Zero) travel = facing;
        previous = at;
        var crossing = motion != null ? motion.Value.Crossing : ObserveCrossing(world, report);
        if (crossing is SurfaceCrossing plan) {
            float phase = motion?.Phase ?? report.Phase, travelOn = motion?.TravelOn ?? report.TravelOn;
            Place = plan.BodyAt(world, phase, travelOn).At;
            toolClearance = AroundLip(Place, plan.Edge, plan.ToHeight - plan.FromHeight);
            if (!wasCrossing) { crossingPose = default; braceLeft = null; }
            if (plan.Tier == SurfaceCrossingTier.HandLanding) LandingMovement = motion?.MovingOn ?? report.MovingOn;
            var climb = crossingPose.Stand(world, pose, plan, phase, yaw, keepFacing, out height, travelOn);
            Crossing = true; StowsProps = plan.StowsProps; UsesOneHand = plan.ClimbingHands == 1;
            speed = 0; Yaw = crossingPose.Yaw;
            return climb;
        }
        if (!nearSteps) {
            height = floor; speed = 0;
            return pose;
        }
        // Sample in the direction actually travelled, including backing or strafing in first person.
        const float reach = .67f;
        float ahead = world.WalkingHeight(at + travel * reach, floor);
        float behind = world.WalkingHeight(at - travel * reach, floor);
        if (Mathf.Abs(world.WalkingHeight(at + travel * 1.38f, floor) - world.WalkingHeight(at - travel * 1.38f, floor)) > .32f &&
            SurfaceLip.TryFind(world, at, travel, -1.38f, 1.38f, out var lip))
            toolClearance = AroundLip(at, lip.Edge, lip.ToHeight - lip.FromHeight);
        float range = Math.Max(floor, Math.Max(ahead, behind)) - Math.Min(floor, Math.Min(ahead, behind));
        var across = facing.Orthogonal() * ActorAnimation.LegSide;
        if (range < .018f && Math.Abs(height - floor) < .004f &&
            Math.Abs(world.WalkingHeight(at + across, floor) - floor) < .018f &&
            Math.Abs(world.WalkingHeight(at - across, floor) - floor) < .018f) {
            height = floor; speed = 0;
            return pose;
        }
        float? ledge = null;
        if (Math.Abs(ahead - behind) > .32f) {
            // Several short treads can span a full stride. Carry the hips along the flight while each boot meets its tread.
            var (lo, hi) = SurfaceLip.Halfway(world, at - travel * reach, at + travel * reach, behind, ahead, 6, floor);
            float phase = Mathf.SmoothStep(-.53f, .53f, (at - (lo + hi) / 2).Dot(travel));
            ledge = Mathf.Lerp(behind, ahead, phase);
            float load = Mathf.Sin(phase * Mathf.Pi);
            pose = pose with {
                Hips = pose.HipHeight - .11f * load,
                Lean = pose.Lean + (ahead > behind ? 18 : 8) * load,
                Head = pose.Head + 7 * load,
                ElbowL = pose.ElbowL + 10 * load,
                ElbowR = pose.ElbowR + 10 * load
            };
        }
        return StairSteps.OnSurface(pose, world, at, facing, travel, floor, ahead - behind, ledge, ref height, ref speed, dt);
    }

    private static float AroundLip(Vector2 at, Vector2 edge, float rise) => Mathf.Abs(rise) < .32f ? 0 :
        1 - Mathf.SmoothStep(1.08f, 1.38f, at.DistanceTo(edge));

    /// <summary>The crossing another machine reports its walker in, fitted to the ledge here once for each new range.</summary>
    private SurfaceCrossing? ObserveCrossing(World world, CrossingRange report) {
        if (!report.Valid) { lastReport = default; return observed = null; }
        if (report.Start != lastReport.Start || report.End != lastReport.End) observed = SurfaceCrossing.Observe(world, report);
        lastReport = report;
        return observed;
    }
}
