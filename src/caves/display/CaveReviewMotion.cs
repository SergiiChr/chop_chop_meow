using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Distance-driven cave poses that the staged review shares with the playable cutaway.</summary>
internal static class CaveReviewMotion {
    internal const float WalkStride = 1.02f, CrawlStride = .39f;
    private const float Stance = .63f;
    public const float EntrySpeed = .90f;
    private const float WalkHips = .772f;
    internal const float BentHips = .578f;

    public static (float Place, float Bend, float Crawl) At(string scene, float t) {
        if (scene == "entry") {
            float place = Math.Min(2.1f, -2.65f + t * EntrySpeed);
            return (place, EntryBend(place), 0);
        }
        float travel = t <= 4.2f ? t * 1.13f : 4.2f * 1.13f + (t - 4.2f) * .58f;
        float at = Math.Min(8.4f, scene == "torch-burn" ? 4.31f + t * .52f : .77f + travel);
        float crawl = Mathf.SmoothStep(4.57f, 5.59f, at);
        float bend = Math.Max(1 - Mathf.SmoothStep(2.65f, 3.48f, at), Mathf.SmoothStep(4.24f, 4.98f, at));
        return (at, bend, crawl);
    }

    public static float EntryBend(float z) => Mathf.SmoothStep(-1.58f, -.66f, z);
    public static float EntryCamera(float z) => Mathf.Lerp(-.65f, z + .44f, Mathf.SmoothStep(-1.3f, 1.5f, z));

    public static void Show(ActorRig rig, float z, float bend, float crawl, bool torch, float recoil = 0, float kick = 0, float tuck = 0) {
        var pose = PoseAt(z, z, bend, crawl, torch, recoil, tuck);
        rig.Root.Position = new Vector3(0, 0, z) - rig.Root.Basis.Z * (.18f * tuck);
        rig.Show(pose, null, false, lit: torch);
        ShowExtras(rig, crawl, torch, recoil, kick);
        if (crawl <= .0001f) {
            var left = Step(z, WalkStride, 0, .105f);
            var right = Step(z, WalkStride, .5f, .105f);
            rig.PlaceBoot(true, new Vector3(.108f, ActorAnimation.AboveSole + left.Y, left.X), Basis.Identity);
            rig.PlaceBoot(false, new Vector3(-.108f, ActorAnimation.AboveSole + right.Y, right.X), Basis.Identity);
        }
    }

    internal static Pose PoseAt(float z, float crawlDistance, float bend, float crawl, bool torch, float recoil, float tuck) {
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

    internal static void ShowExtras(ActorRig rig, float crawl, bool torch, float recoil, float kick) {
        if (torch && crawl > .42f)
            rig.AimHeldTorch(new Vector3(-.18f + .09f * recoil, Mathf.Lerp(.64f, .30f, crawl) - .06f * recoil, .85f));
        if (kick > 0) rig.PlaceBoot(true, new Vector3(.118f, .11f + .11f * kick, -.30f - .38f * kick), Basis.Identity);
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
        var (raise, outward, elbow, roll) = ArmReach.ArmTo(ArmReach.ToTrunk(pose, contact), left,
            new Vector3(0, -.26f, -.75f), ActorRig.Palm, support: line);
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
