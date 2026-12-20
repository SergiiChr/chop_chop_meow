using System;
using Godot;

namespace ChopChopMeow;

/// <summary>A figure bent over under a low ceiling or on hands and knees in a crawl, posed by the ground it has covered.</summary>
internal static class CavePoses {
    internal const float WalkStride = 1.02f, CrawlStride = .39f;
    private const float Stance = .63f;
    private const float WalkHips = .772f;
    internal const float BentHips = .578f;
    /// <summary>Metres over the floor that a hand holds a lantern in a crawl: the lantern hangs below it, clear of the floor.</summary>
    private const float LanternHand = .5f, LanternAhead = .82f;

    /// <summary>Whether a foot reaches the floor between two points in the bent walk, forward or backward.</summary>
    internal static bool BentFootLanded(float from, float to) {
        const float step = WalkStride / 2;
        if (to >= from) return Mathf.FloorToInt(from / step) != Mathf.FloorToInt(to / step);
        const float backwardLanding = Stance * WalkStride;
        return Mathf.CeilToInt((from - backwardLanding) / step) != Mathf.CeilToInt((to - backwardLanding) / step);
    }

    /// <summary>
    /// The pose of a figure bent over or on hands and knees, by the ground it has covered.
    /// On hands and knees its left hand holds a <paramref name="torch"/> under its face, or a <paramref name="lantern"/>
    /// out in front, high enough that it hangs clear of the floor; otherwise that hand is on the floor too.
    /// </summary>
    internal static Pose PoseAt(float z, float crawlDistance, float bend, float crawl, bool torch, bool lantern, float recoil, float tuck) {
        var left = Step(z, WalkStride, 0, .105f);
        var right = Step(z, WalkStride, .5f, .105f);
        float bob = .017f * MathF.Cos(z / WalkStride * Mathf.Tau * 2);
        float hips = Mathf.Lerp(WalkHips, BentHips, bend) + bob * (1 - bend * .45f);
        float arm = 22 * MathF.Sin(z / WalkStride * Mathf.Tau);
        var walking = new Pose(Lean: Mathf.Lerp(4, 56, bend), Head: -27 * bend,
            Twist: arm * .095f, Sway: arm * .07f, Hips: hips,
            RaiseL: torch ? 12 - 16 * bend : arm, ElbowL: torch ? 68 - 26 * bend : 19,
            RaiseR: -arm, ElbowR: 20 + bend * 17).WithLegs(
                BridgeLeg(hips, left), BridgeLeg(hips, right));
        var low = LowPose(crawlDistance);
        var pose = Pose.Lerp(walking, low, crawl);
        if (crawl > 0) {
            pose = pose with { Head = pose.Head + 13 * recoil, Twist = pose.Twist - 9 * recoil };
            var handL = Step(crawlDistance, CrawlStride, .5f, .075f);
            var handR = Step(crawlDistance, CrawlStride, 0, .075f);
            var leftContact = torch
                ? new Vector3(.18f + .045f * recoil, .17f - .018f * recoil, .27f + .30f * handL.X - .045f * recoil)
                : lantern ? new Vector3(.2f, LanternHand, LanternAhead)
                : new Vector3(.176f, .054f + handL.Y, .52f + handL.X);
            pose = Support(pose, true, leftContact, crawl);
            pose = Support(pose, false, new Vector3(-.176f, .054f + handR.Y, .52f + handR.X), crawl);
        }
        if (tuck > 0) {
            var tucked = new Pose(Lean: 48, Head: -27, Hips: .21f,
                RaiseL: 57, ElbowL: 94, RaiseR: 59, ElbowR: 90,
                SwingL: 71, KneeL: 146, SwingR: 68, KneeR: 140, FootL: 29, FootR: 24);
            pose = Pose.Lerp(pose, tucked, tuck);
        }
        return pose;
    }

    /// <summary>
    /// A fist of a figure on hands and knees driven out at a wolf's muzzle in front of it, <paramref name="punch"/>
    /// from 0 to 1 of the way out toward <paramref name="target"/> (<see cref="CrawlBlows.Fist"/>): the right fist, or
    /// the left one with the light it holds.
    /// </summary>
    internal static Pose Punch(Pose pose, float punch, bool left, Vector3? target) =>
        Support(pose, left, CrawlBlows.Fist(punch, left, target), Math.Min(1, punch * 3));

    internal static void ShowExtras(ActorRig rig, float crawl, bool torch, float recoil, float kick, float punch, Vector3? target) {
        // A torch held under the face, or thrust flame first at a wolf in front.
        if (torch && crawl > .42f)
            rig.AimHeldTorch(new Vector3(-.18f + .09f * recoil, Mathf.Lerp(.64f, .30f, crawl) - .06f * recoil, .85f)
                .Lerp(new Vector3(0, .22f, 1), Math.Min(1, punch * 3)));
        if (kick > 0) rig.PlaceBoot(true, CrawlBlows.Boot(kick, target), Basis.Identity);
    }

    private static Pose LowPose(float z) {
        var l = Step(z, CrawlStride, 0, .065f);
        var r = Step(z, CrawlStride, .5f, .065f);
        float left = Mathf.RadToDeg(MathF.Asin(Math.Clamp((.15f + l.X) / ActorAnimation.Thigh, -.93f, .93f)));
        float right = Mathf.RadToDeg(MathF.Asin(Math.Clamp((.15f + r.X) / ActorAnimation.Thigh, -.93f, .93f)));
        const float calf = 102;
        float Floor(float angle) => .064f + ActorAnimation.LegDrop + ActorAnimation.Thigh * Mathf.Cos(Mathf.DegToRad(angle));
        float hips = Math.Max(Floor(left) - l.Y * .73f, Floor(right) - r.Y * .73f);
        return new Pose(Lean: 86, Head: -45, Twist: (left - right) * .12f, Hips: hips,
            SwingL: left, KneeL: left + calf + l.Y * 150, FootL: 42, SplayL: 5,
            SwingR: right, KneeR: right + calf + r.Y * 150, FootR: 42, SplayR: 5);
    }

    private static Pose Support(Pose pose, bool left, Vector3 contact, float weight) {
        // The hand follows the same floor contact while the arm bends along the player's side.
        var side = left ? Vector3.Right : Vector3.Left;
        var outwards = ArmReach.TrunkBasis(pose).Inverse() * side;
        var line = new ArmReach.ElbowSupport(outwards, .193f, 1);
        // The elbow points back toward the feet, and a little up.
        // Pointing it mostly up would put it in line with the arm at the end of a reach forward, where it would flip over.
        var (raise, outward, elbow, roll) = ArmReach.ArmTo(ArmReach.ToTrunk(pose, contact), left,
            new Vector3(0, -.8f, -.25f), ActorRig.Palm, support: line);
        var aimed = ArmReach.WithArm(pose, left, raise, outward, elbow, weight);
        return left ? aimed with { ArmRollL = roll * weight } : aimed with { ArmRollR = roll * weight };
    }

    internal static ActorAnimation.LegAngles BridgeLeg(float hips, Vector2 foot) {
        float down = Math.Max(.17f, hips - ActorAnimation.Sole - foot.Y);
        float thigh = ActorAnimation.Thigh, shin = ActorAnimation.Shin;
        float reach = Math.Clamp(new Vector2(foot.X, down).Length(), .03f, thigh + shin - .0001f);
        float knee = MathF.PI - MathF.Acos(Math.Clamp((thigh * thigh + shin * shin - reach * reach) / (2 * thigh * shin), -1, 1));
        float swing = MathF.Atan2(foot.X, down) + MathF.Acos(Math.Clamp((thigh * thigh + reach * reach - shin * shin) / (2 * thigh * reach), -1, 1));
        return new ActorAnimation.LegAngles(Mathf.RadToDeg(swing), Mathf.RadToDeg(knee), Mathf.RadToDeg(swing - knee));
    }

    /// <summary>Forward reach and lift, with the planted contact stationary until it lifts.</summary>
    private static Vector2 Step(float distance, float stride, float offset, float lift) {
        float phase = Mathf.PosMod(distance / stride + offset, 1);
        float half = stride * Stance / 2;
        if (phase < Stance) return new Vector2(half - phase * stride, 0);
        float swing = (phase - Stance) / (1 - Stance);
        return new Vector2(Mathf.Lerp(-half, half, Mathf.SmoothStep(0, 1, swing)), lift * Mathf.Sin(Mathf.Pi * swing));
    }
}
