using Godot;

namespace ChopChopMeow;

/// <summary>Draws the lift, the walk with the player cradled against the chest, and the return to the ground.</summary>
internal sealed class RescueCarryView {
    private const float LiftSeconds = .76f;
    private static readonly Basis Across = new Basis(Vector3.Up, Mathf.Pi / 2) * new Basis(Vector3.Right, -Mathf.Pi / 2);
    private static readonly Basis OnSide = Across * new Basis(Vector3.Up, Mathf.Pi / 2);
    private float progress;
    internal int Carrier { get; private set; }
    private Transform3D ground, lastFrame;
    private Pose lastStride;
    private Transform3D? placed;
    private Pose resting;
    private Transform3D leftBoot, rightBoot;
    private Quaternion head;

    /// <summary>Where to turn for the lift, before the player has settled in the rescuer's arms.</summary>
    internal Vector2? PickupAt => progress < .35f ? new Vector2(ground.Origin.X, ground.Origin.Z) : null;

    internal void RememberGround(ActorRig patient) {
        ground = placed ?? new Transform3D(patient.Root.Basis, patient.Torso.GlobalPosition);
        resting = patient.ShownPose;
        head = patient.Head.Quaternion;
        leftBoot = patient.BootTransform(true);
        rightBoot = patient.BootTransform(false);
        if (placed != null) Place(patient, ground);
    }

    internal void Show(ActorRig patient, ActorRig? carrier, int carrierId, float dt) {
        if (carrierId != 0) {
            Carrier = carrierId;
            lastFrame = carrier!.Root.Transform;
            lastStride = carrier.ShownPose;
            // A player joining in the middle of a rescue sees the carry already in progress.
            if (ground.Basis == default) { RememberGround(patient); progress = 1; }
            placed = null;
        } else {
            // Keep the landing fixed even when the worker has already set off for the next job.
            placed ??= ByFeet(lastFrame, patient.Torso.GlobalPosition.Y);
            RememberGround(patient);
        }
        float apart = carrier == null ? 0 : lastFrame.Origin.DistanceTo(carrier.Root.Position);
        progress = Mathf.MoveToward(progress, carrierId != 0 ? 1 : 0, dt / LiftSeconds);
        progress = Mathf.Min(progress, 1 - Mathf.SmoothStep(0, .85f, apart));
        if (progress == 0) { Carrier = 0; return; }

        // Someone caught before they land folds straight into the arms.
        bool catching = ground.Basis.Y.Y > .05f;
        float grip = Mathf.SmoothStep(0, catching ? .65f : .35f, progress) * (1 - Mathf.SmoothStep(.18f, .8f, apart));
        float lift = Mathf.SmoothStep(catching ? .1f : .28f, 1, progress);
        float bend = grip * (1 - lift) * (catching ? .4f : 1);
        var stride = carrier?.ShownPose ?? lastStride;
        var pose = stride with {
            Lean = Mathf.Lerp(stride.Lean, -6, grip) + 64 * bend,
            Twist = stride.Twist * (1 - .7f * grip),
            Sway = stride.Sway * (1 - .5f * grip),
            Head = Mathf.Lerp(stride.Head, 15 - 10 * lift, grip),
            HipShift = stride.HipShift - .14f * bend,
            Hips = stride.HipHeight - .39f * bend
        };

        // Gather the player in front of the knees before rolling them up against the chest.
        var hips = new Vector3(.015f, lastStride.HipHeight + .215f, .26f);
        var turn = Basis.FromEuler(new Vector3(0, Mathf.DegToRad(pose.Twist), Mathf.DegToRad(pose.Sway)));
        var high = lastFrame * new Transform3D(turn * Across, hips);
        if (lift < 1) {
            var low = catching || placed != null ? ground : ground.InterpolateWith(ByFeet(lastFrame, ground.Origin.Y), grip);
            high = low.InterpolateWith(high, lift);
        }
        Cradle(patient, high, lift, lastStride.Sway);
        if (carrier != null) Support(carrier, patient, pose, grip, bend);
    }

    private static Transform3D ByFeet(Transform3D frame, float height) {
        var at = frame * new Vector3(0, 0, .465f);
        var facing = new Basis(Vector3.Up, frame.Basis.GetEuler().Y);
        return new Transform3D(facing * OnSide, at with { Y = height });
    }

    private static void Place(ActorRig patient, Transform3D hips) {
        hips.Origin -= hips.Basis.Y * patient.ShownPose.HipHeight;
        patient.Root.Transform = hips;
    }

    private void Cradle(ActorRig patient, Transform3D hips, float lift, float swing) {
        var carried = new Pose(Lean: 34, Head: 21 + swing, Hips: Knockdown.FallHips,
            RaiseR: -49 + 1.6f * swing, OutR: 13, ElbowR: 10,
            SwingL: 32, KneeL: 103 + 1.5f * swing, SwingR: 27, KneeR: 97 + 1.5f * swing, FootL: 23, FootR: 28);
        // The inner forearm rests across the stomach. The outer one hangs free.
        var (folded, roll) = ArmReach.WithHandAt(carried, true, new Vector3(-.08f, .16f, .145f), new Vector3(.45f, -1, .05f));
        patient.Show(Pose.Lerp(resting, folded with { ArmRollL = roll }, lift), null, false, closeEyes: true);
        Place(patient, hips);
        patient.TipHead(-12 + swing);
        patient.Head.RotateObjectLocal(Vector3.Up, Mathf.DegToRad(19));
        if (lift >= 1) return;
        patient.Head.Quaternion = head.Slerp(patient.Head.Quaternion, lift);
        Unfold(patient, true, leftBoot, lift);
        Unfold(patient, false, rightBoot, lift);
    }

    private static void Unfold(ActorRig patient, bool left, Transform3D start, float lift) {
        var foot = start.InterpolateWith(patient.BootTransform(left), lift);
        patient.PlaceBoot(left, foot.Origin, foot.Basis);
    }

    private static void Support(ActorRig carrier, ActorRig patient, Pose pose, float grip, float bend) {
        // The right forearm goes under the pack and the left under both thighs just above the knees.
        var back = patient.WornPackBody!.ToGlobal(new Vector3(-.07f, -.07f, -.095f));
        var thigh = patient.LegJoints(false);
        var knees = patient.Root.ToGlobal(thigh.Hip.Lerp(thigh.Knee, .8f)) - Vector3.Up * .105f;
        var (leftArm, leftRoll) = ArmReach.Reaching(pose, knees, carrier.Root.Transform, true, grip, new Vector3(.4f, -1, -.2f));
        var (arms, rightRoll) = ArmReach.Reaching(leftArm, back, carrier.Root.Transform, false, grip, new Vector3(-.4f, -1, -.2f));
        var left = bend > 0 ? Plant(carrier, true) : default;
        var right = bend > 0 ? Plant(carrier, false) : default;
        carrier.Show(arms with { ArmRollL = leftRoll, ArmRollR = rightRoll }, null, false);
        if (bend <= 0) return;
        carrier.PlaceBoot(true, left.Origin, left.Basis);
        carrier.PlaceBoot(false, right.Origin, right.Basis);
    }

    private static Transform3D Plant(ActorRig carrier, bool left) {
        var boot = carrier.BootTransform(left);
        var (toe, heel) = carrier.BootSole(left);
        boot.Origin.Y -= Mathf.Min(0, Mathf.Min(toe.Y, heel.Y));
        return boot;
    }
}
