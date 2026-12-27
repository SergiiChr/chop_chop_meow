using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The knees give way, then the player lands on one hip and rolls onto the lower arm.</summary>
internal static class TemperatureCollapseView {
    private const float HipLands = .74f, ShoulderLands = 1.04f, BootHalfWidth = .071f;
    internal const float Settled = 1.32f;

    private static readonly (float At, Pose Pose)[] Slump = [
        (0, new(Lean: 1)),
        (.27f, new(Lean: 10, Head: 21, Sway: -5, Twist: 4, RaiseL: 12, ElbowL: 7, RaiseR: 13, ElbowR: 9)),
        (.48f, new(Lean: 24, Head: 23, Sway: -15, Twist: 10, RaiseL: 18, OutL: 24, RaiseR: 25, OutR: 10, ElbowR: 22)),
        (.63f, new(Lean: 25, Head: 17, Sway: -23, Twist: 15, RaiseL: 19, OutL: 35, RaiseR: 38, OutR: 18, ElbowR: 29)),
        (HipLands, new(Lean: 15, Head: 20, Sway: -14, Twist: 11, RaiseR: 55, OutR: 18, ElbowR: 44)),
        (.82f, new(Lean: 11, Head: 24, Sway: -5, Twist: 7, RaiseR: 63, OutR: 14, ElbowR: 52)),
        (ShoulderLands, new(Lean: 14, Head: 8, Sway: 8, Twist: 5)),
        (1.14f, new(Lean: 10, Head: 15, Sway: 6, Twist: 3)),
        (Settled, new(Lean: 11, Head: 19, Sway: 6, Twist: 4))
    ];

    internal static void Draw(ActorRig rig, ActorState actor, Vector3 feet, float elapsed, bool torch) {
        float time = Math.Min(elapsed, Settled);
        float sag = Mathf.SmoothStep(actor.FromMoving ? ActorAnimation.BlendSeconds : 0, .48f, time);
        float drop = Math.Clamp((time - .34f) / (HipLands - .34f), 0, 1);
        float roll = Mathf.SmoothStep(.5f, .94f, time);
        float land = Math.Clamp((time - HipLands) / (ShoulderLands - HipLands), 0, 1);
        float tip = 32 * drop * drop + 58 * land;
        // The hip drops faster until it takes the weight.
        // The shoulders keep turning over it.
        var hips = new Vector3(.12f * Mathf.SmoothStep(.26f, HipLands, time),
            .82f - .065f * sag - .58f * drop * drop, -.275f * Mathf.SmoothStep(.34f, HipLands, time));
        var tilt = new Basis(Vector3.Right, -Mathf.DegToRad(tip)) * new Basis(Vector3.Up, Mathf.DegToRad(90 * roll));
        // A player already down when the settlement loads has no standing pose to blend from.
        if (time == Settled) actor.Blend = 1;
        var pose = actor.AtWork(ActorAnimation.Flow(time, Slump));
        bool finishingStep = actor.Blend < 1 && actor.FromMoving;
        if (finishingStep) hips.Y = pose.HipHeight;
        pose = pose with { Hips = Knockdown.FallHips, HipShift = 0 };
        // A small breath lifts the upper shoulder.
        // The cheek and both hands stay on the ground.
        float breath = .5f - .5f * Mathf.Cos(Mathf.Tau * Math.Max(0, elapsed - Settled) / ActorAnimation.Duration(ActorAction.Idle));
        pose = pose with { Sway = pose.Sway + .8f * breath, Twist = pose.Twist + 1.2f * breath };
        var local = new Transform3D(tilt, hips - tilt * (Vector3.Up * pose.HipHeight));
        var fromGround = local.AffineInverse();
        var toTrunk = (tilt * ArmReach.TrunkBasis(pose)).Transposed();
        Hand(true, new(.63f, .045f, -.89f), Mathf.SmoothStep(.39f, HipLands, time));
        Hand(false, new(.44f, .048f, -.42f), Mathf.SmoothStep(.72f, 1.13f, time));
        actor.HipHeight = pose.HipHeight;
        actor.Lift = actor.LiftSpeed = 0;
        actor.OnSteps = false;
        var facing = new Basis(Vector3.Up, actor.Yaw);
        rig.Root.Transform = new Transform3D(facing, feet) * local;
        rig.Show(pose, null, false, lit: torch, closeEyes: time >= .27f);
        rig.TipHead(-41 * Mathf.SmoothStep(.85f, 1.12f, time) - 4 * breath);
        if (torch) rig.AimHeldTorch(fromGround.Basis * new Vector3(1, 1 - Mathf.SmoothStep(.3f, .68f, time), -.35f));
        if (finishingStep) return;
        Boot(true, .51f, 1.025f, .03f, .45f);
        Boot(false, .69f, 1.2f, .04f, .22f);

        void Hand(bool left, Vector3 at, float weight) {
            if (weight <= 0) return;
            var bend = left ? new Vector3(0, -.6f, 1) : new Vector3(.25f, -.75f, 1);
            ArmReach.ElbowSupport? floor = left ? new(toTrunk * Vector3.Up, .055f - hips.Y,
                Mathf.SmoothStep(.86f, ShoulderLands, time)) : null;
            var (raise, outward, elbow, rollArm) = ArmReach.ArmTo(toTrunk * (at - hips), left,
                toTrunk * bend, ActorRig.Palm, support: floor);
            pose = ArmReach.WithArm(pose, left, raise, outward, elbow, weight);
            pose = left ? pose with { ArmRollL = rollArm * weight } : pose with { ArmRollR = rollArm * weight };
        }

        // Each boot stays flat until the leg unloads.
        // The upper boot comes to rest on the lower shin.
        void Boot(bool left, float start, float end, float x, float z) {
            float travel = Mathf.SmoothStep(start, end, time);
            float side = left ? BodySide.Left : BodySide.Right;
            float turn = Mathf.Pi / 2 * travel;
            var boot = new Basis(Vector3.Right, -turn) * new Basis(Vector3.Up, turn);
            float height = ActorAnimation.AboveSole * boot.Y.Y - BootHalfWidth * boot.X.Y + ActorAnimation.Heel * boot.Z.Y;
            boot *= new Basis(Vector3.Right, Mathf.DegToRad(left ? 27 : 56) * travel);
            float outwards = left ? .12f * Mathf.Sin(Mathf.Pi * travel) : 0;
            float stack = left ? 0 : .142f * travel;
            var ankle = new Vector3(Mathf.Lerp(side * ActorAnimation.LegSide, x, travel) + outwards,
                height + stack + .18f * travel * (1 - travel), z * travel);
            float lift = left ? 0 : .68f * Mathf.SmoothStep(.56f, .775f, time) - .75f * Mathf.SmoothStep(.775f, 1.16f, time);
            var bend = new Vector3(roll, lift, 1 - roll);
            rig.PlaceBoot(left, fromGround * ankle, fromGround.Basis * boot, bendToward: fromGround.Basis * bend);
        }
    }
}
