using System;
using Godot;

namespace ChopChopMeow;

/// <summary>One boot is swept out by the tusks. The other bears the weight until it can step back or the body falls.</summary>
internal sealed class ShoveView {
    private static readonly Pose Idle = ActorAnimation.PoseAt(ActorAction.Idle, 0, false);
    /// <summary>How many seconds the drawn motion may run ahead of the last step from the game.</summary>
    private const float MostAhead = .1f;
    private Pose from;
    private float fromYaw;
    private Vector3? shown;
    private float clock;

    internal void End() => shown = null;

    internal void Show(ActorRig rig, ActorState state, World world, Shove hit, bool lit, float dt) {
        var which = new Vector3(hit.X, hit.Y, hit.Direction);
        if (shown != which) {
            shown = which;
            clock = hit.Age;
            from = rig.ShownPose;
            fromYaw = state.Yaw;
        }
        // A window gets the game's steps in groups, so the motion runs on between them and never far ahead.
        clock = Math.Clamp(clock + dt, hit.Age, Math.Min(hit.Age + MostAhead, hit.Duration));
        float age = clock;
        var at = hit.At(age);
        float floor = world.WalkingHeight(at);
        float yaw = Mathf.LerpAngle(fromYaw, ActorAnimation.Yaw(-hit.Away, fromYaw), Mathf.SmoothStep(0, .2f, age));
        float side = hit.Left ? 1 : -1;
        var forward = ActorAnimation.Forward(yaw);
        var feet = new Vector3(at.X, floor, at.Y);
        var pose = Stumble(world, hit, at, -hit.Away, floor, age, side);
        float tip = 0;
        if (hit.Knockdown && age > Shove.Trip) {
            (pose, tip, var hips) = Fall(world, hit, at, -hit.Away, floor, age, side);
            feet = Knockdown.FallRoot(feet, forward, tip, hips);
        }
        pose = Pose.Lerp(from, pose, Mathf.SmoothStep(0, Shove.HitPause + .045f, age));
        state.Position = at;
        state.Yaw = yaw; state.Turning.Hold(yaw);
        state.HipHeight = pose.HipHeight; state.Lift = state.LiftSpeed = 0; state.OnSteps = false;
        state.Surface = default;
        rig.Root.Position = feet;
        rig.Root.Rotation = new Vector3(-tip, yaw, 0);
        rig.Show(pose, null, false, lit: lit);
    }

    private static Pose Stumble(World world, Shove hit, Vector2 at, Vector2 forward, float floor, float age, float side) {
        float swept = Mathf.SmoothStep(Shove.HitPause, .17f, age);
        float strike = swept * (1 - Mathf.SmoothStep(.20f, .41f, age));
        float catchStep = Mathf.SmoothStep(.25f, .45f, age);
        float settle = Mathf.SmoothStep(.46f, Shove.StumbleSeconds, age);
        float check = Mathf.SmoothStep(.25f, .39f, age) * (1 - settle);
        float hips = .78f - .11f * strike - .08f * check;
        var pose = new Pose(Lean: -29 * strike + 22 * check, Twist: side * (22 * strike - 13 * check),
            Head: 20 * strike - 6 * check, Hips: hips, Sway: side * (21 * strike - 11 * check));
        pose = Arms(pose, hit.Left, 52 * strike + 33 * check, 39 * strike + 24 * check, 43 * strike + 26 * check);
        // The weight-bearing boot stays at the point of contact until it lifts to catch up with the swept boot.
        float travel = hit.Start.DistanceTo(at);
        float sweptBoot = (travel - (hit.Travel + .25f) * swept) * (1 - settle);
        float plantedBoot = (travel + .08f) * (1 - catchStep) - .09f * catchStep * (1 - settle);
        float sweptLift = .18f * swept * (1 - Mathf.SmoothStep(.16f, .25f, age)) + .06f * Mathf.Sin(settle * Mathf.Pi);
        float catchLift = .16f * Mathf.Sin(catchStep * Mathf.Pi);
        return Pose.Lerp(Feet(world, pose, at, forward, floor, hit.Left, sweptBoot, sweptLift, plantedBoot, catchLift), Idle, settle);
    }

    private static (Pose Pose, float Tip, Vector2 Hips) Fall(World world, Shove hit, Vector2 at, Vector2 forward, float floor, float age, float side) {
        float down = Mathf.SmoothStep(Shove.Trip, Shove.Land, age);
        var bracing = Arms(new Pose(Lean: 12, Twist: side * 11, Head: 23, Sway: side * 8,
            SwingL: 21, KneeL: 36, SwingR: 12, KneeR: 25), hit.Left, 37, 66, 44);
        var (fallen, tip, hips) = FallBackView.FallingBack(bracing, down, -.13f);
        // Tuck the chin on landing, keep one knee bent and reach out with the other arm to catch the fall.
        float landed = Mathf.SmoothStep(.68f, 1, down);
        fallen = Pose.Lerp(fallen, Arms(new Pose(Hips: Knockdown.FallHips, Head: 12, Twist: side * 7,
            SwingL: hit.Left ? 18 : 4, KneeL: hit.Left ? 50 : 8,
            SwingR: hit.Left ? 4 : 18, KneeR: hit.Left ? 8 : 50), hit.Left, -5, 62, 28), landed);
        if (age < Shove.Trip + .09f) {
            var caught = Stumble(world, hit, at, forward, floor, Shove.Trip, side);
            float blend = Mathf.SmoothStep(Shove.Trip, Shove.Trip + .09f, age);
            hips.Y = Mathf.Lerp(caught.HipHeight, hips.Y, blend);
            fallen = Pose.Lerp(caught, fallen, blend);
        }
        // Roll forward to get a boot under the hips before pushing up through a crouch.
        float sitUp = Mathf.SmoothStep(Shove.GetUp, 1.23f, age);
        float stand = Mathf.SmoothStep(1.22f, Shove.KnockdownSeconds, age);
        float gettingUp = sitUp * (1 - stand);
        var rising = Arms(new Pose(Lean: 42 * gettingUp, Head: -15 * gettingUp, Hips: Mathf.Lerp(.56f, Idle.HipHeight, stand),
            Twist: side * -12 * gettingUp, Sway: side * -7 * gettingUp), !hit.Left, 28 * gettingUp, 20 * gettingUp, 32 * gettingUp);
        rising = Feet(world, rising, at, forward, floor, hit.Left, -.24f * (1 - stand), 0, .20f * (1 - stand), 0);
        hips = hips.Lerp(new Vector2(0, rising.HipHeight), sitUp);
        var body = Pose.Lerp(fallen, Pose.Lerp(rising, Idle, stand), sitUp) with { Hips = Knockdown.FallHips };
        return (body, Mathf.DegToRad(Mathf.Lerp(tip, 0, sitUp)), hips);
    }

    private static Pose Arms(Pose pose, bool left, float raise, float spread, float elbow) =>
        left ? pose with {
            RaiseL = 6 + raise,
            OutL = 7 + spread,
            ElbowL = 12 + elbow,
            RaiseR = 6 - raise * .32f,
            OutR = 7 + spread * .75f,
            ElbowR = 12 + elbow * .61f
        } : pose with {
            RaiseR = 6 + raise,
            OutR = 7 + spread,
            ElbowR = 12 + elbow,
            RaiseL = 6 - raise * .32f,
            OutL = 7 + spread * .75f,
            ElbowL = 12 + elbow * .61f
        };

    private static Pose Feet(World world, Pose pose, Vector2 at, Vector2 forward, float floor, bool left,
        float swept, float sweptLift, float planted, float plantedLift) {
        var across = BodySide.Out(forward, left ? BodySide.Left : BodySide.Right) * .14f;
        var strike = new Vector2(swept, sweptLift + world.WalkingHeight(at + across + forward * swept) - floor);
        var support = new Vector2(planted, plantedLift + world.WalkingHeight(at - across + forward * planted) - floor);
        return left ? ActorAnimation.OnUnevenGround(pose, strike, support) : ActorAnimation.OnUnevenGround(pose, support, strike);
    }
}
