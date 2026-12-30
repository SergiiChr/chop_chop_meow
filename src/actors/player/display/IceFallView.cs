using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The boots drop through the sheet. Two attempts to lift the chest over the rim each break more ice off.</summary>
internal sealed class IceFallView {
    private Pose standing;
    private float yaw;
    private IceFall? shown;
    private float lastAge;

    internal void Show(ActorRig rig, ActorState state, PlayerState player, IceFall fall, WorldView view) {
        float age = Math.Max(0, view.World.Time - fall.StartedAt);
        if (shown != fall) {
            standing = rig.ShownPose;
            yaw = state.Yaw;
            shown = fall;
            lastAge = age;
        }
        var at = fall.Start.Lerp(player.Pos, Mathf.SmoothStep(0, .49f, age));
        var (pose, drop) = Struggle(age);
        state.Position = at;
        state.Yaw = yaw;
        state.Turning.Hold(yaw);
        state.Surface = default;
        rig.Root.Position = new Vector3(at.X, LakeIce.Level - drop, at.Y);
        rig.Root.Rotation = new Vector3(0, yaw, 0);
        rig.Show(Pose.Lerp(standing, pose, Mathf.SmoothStep(0, .23f, age)), null, false, closeEyes: age > 3.3f);
        if (lastAge < .45f && age >= .45f)
            view.Burst(WorldView.To3(player.Pos, LakeIce.Level), WorldView.Splash, 28, 3.4f, .58f, Movement.Gravity, .08f);
        if (lastAge < IceFall.FirstSlip && age >= IceFall.FirstSlip || lastAge < IceFall.SecondSlip && age >= IceFall.SecondSlip) {
            view.Burst(rig.Root.Transform * rig.Fist(true), WorldView.Splash, 11, 2.2f, .43f, Movement.Gravity, .072f);
            view.Burst(rig.Root.Transform * rig.Fist(false), WorldView.Splash, 11, 2.2f, .43f, Movement.Gravity, .072f);
        }
        lastAge = age;
    }

    internal static (Pose Pose, float Drop) Struggle(float age) {
        float first = Push(age, IceFall.FirstSlip);
        float second = Push(age, IceFall.SecondSlip);
        float push = first + second;
        float sink = Mathf.SmoothStep(3.05f, IceFall.Seconds, age);
        float kick = MathF.Sin(age * 15) * (1 - sink);
        float drop = Math.Min(.5f * Movement.Gravity * age * age, 1.31f - .27f * push + .018f * kick + .64f * sink);
        var pose = new Pose(Hips: .78f, Lean: 8 + 14 * push, Head: -18 - 12 * push + 29 * sink, Sway: kick * 4,
            SwingL: 16 + kick * 23, SwingR: 16 - kick * 23, KneeL: 38 + kick * 22, KneeR: 38 - kick * 22,
            RaiseL: 91, OutL: 48, ElbowL: 26, RaiseR: 96, OutR: 53, ElbowR: 20);
        float reach = Mathf.SmoothStep(.33f, .73f, age) * (1 - Mathf.SmoothStep(3.06f, 3.65f, age));
        if (reach <= 0) return (pose, drop);
        pose = Hand(pose, drop, age, reach, BodySide.Left);
        pose = Hand(pose, drop, age, reach, BodySide.Right);
        return (pose, drop);
    }

    private static float Push(float age, float slip) =>
        Mathf.SmoothStep(slip - .55f, slip, age) * (1 - Mathf.SmoothStep(slip, slip + .30f, age));

    private static Pose Hand(Pose pose, float drop, float age, float reach, int side) {
        bool left = side == BodySide.Left;
        float beat = age + (left ? .05f : 0);
        float slip = age < 1.92f ? IceFall.FirstSlip : IceFall.SecondSlip;
        float hold = Mathf.SmoothStep(slip - .86f, slip - .56f, beat) * (1 - Mathf.SmoothStep(slip, slip + .17f, age));
        float stroke = MathF.Sin(beat * 10);
        float lip = slip == IceFall.FirstSlip ? .295f : .34f;
        var grip = new Vector3(side * (.263f + .04f * stroke * (1 - hold)),
            drop + Mathf.Lerp(-.07f + .17f * stroke, .042f, hold), Mathf.Lerp(.19f, lip, hold));
        var (raise, outward, elbow, roll) = ArmReach.ArmTo(ArmReach.ToTrunk(pose, grip), left, new Vector3(side, .26f, -.25f), ActorRig.Palm);
        var reached = ArmReach.WithArm(pose, left, raise, outward, elbow, reach);
        return left ? reached with { ArmRollL = roll * reach } : reached with { ArmRollR = roll * reach };
    }
}
