using Godot;

namespace ChopChopMeow;

/// <summary>Shoulders brace, roll toward the wall and give way while the wolf keeps its grip on the boot.</summary>
internal static class CaveDragMotion {
    internal const float Stride = .63f;

    public static void Show(ActorRig rig, float z, float distance, float kick, bool feeding, bool lit) {
        float phase = Mathf.PosMod(distance / Stride, 1);
        float brace = feeding ? 0 : Window(.02f, .19f, .38f, .67f, phase);
        float wall = feeding || lit ? 0 : Window(.12f, .32f, .53f, .77f, phase);
        float give = feeding ? 0 : Window(.51f, .64f, .71f, .92f, phase);
        float twist = 17 * wall + 8 * brace - 10 * give;
        float heave = 6.4f * brace + 2.1f * wall - 7.8f * give;
        float shift = -.081f * wall + .051f * give - .017f * brace;
        float lift = .200f + .021f * brace + .010f * wall - .010f * give;
        // Across a bend the torso points along the chord between the feet and shoulders.
        float heading = Mathf.Atan2(CaveDenPath.Center(z + .15f) - CaveDenPath.Center(z - 1.15f), 1.30f);
        var rotation = new Basis(Vector3.Up, Mathf.Pi + heading + Mathf.DegToRad(3.2f * wall - 4 * give))
            * new Basis(Vector3.Right, Mathf.DegToRad(88 - heave)) * new Basis(Vector3.Up, Mathf.DegToRad(twist));
        var root = new Transform3D(rotation, CaveDenPath.Bend(new Vector3(shift, lift, z + .15f)));
        var pose = new Pose(Hips: .80f, Head: 20 + 15 * brace - 12 * give, Twist: -15 * wall + 13 * give,
            Lean: 5 * give - 5 * brace, Sway: 9 * wall - 5 * brace, SwingL: 17 * kick,
            KneeL: 11 - 9 * kick, SwingR: 11 + 11 * give - 6 * brace, KneeR: 19 + 13 * wall, SplayR: 5);
        float anchor = z - phase * Stride;
        var near = CaveDenPath.Bend(new Vector3(.15f, .10f + .06f * give, z - 1.10f))
            .Lerp(CaveDenPath.Bend(new Vector3(.20f, .027f, anchor - 1.13f)), brace);
        float handAt = anchor - 1.05f;
        float width = CaveDenPath.HalfWidth(handAt);
        float grip = wall * (1 - Mathf.SmoothStep(.44f, .57f, width));
        var far = lit ? CaveDenPath.Bend(new Vector3(-.13f, .22f, z - 1.18f))
            : CaveDenPath.Bend(new Vector3(-.18f, .13f + .09f * give, z - 1.13f))
                .Lerp(CaveReviewSet.DenWallGrip(handAt, .19f), grip);
        pose = ReachPad(pose, root, near, left: false);
        pose = ReachPad(pose, root, far, left: true);
        rig.Root.Transform = root;
        rig.Show(pose, null, false, lit: lit);
        rig.TipHead(10 * wall - 7 * give);
        if (lit) rig.AimHeldTorch(rotation.Inverse() * new Vector3(.17f, .34f, -.83f).Rotated(Vector3.Up, heading));
    }

    internal static Vector3 BootGrip(ActorRig rig) => rig.Root.Transform * rig.BootSole(true).Heel + new Vector3(0, .045f, .014f);

    internal static Pose ReachPad(Pose pose, Transform3D root, Vector3 aim, bool left) {
        var (raise, outward, elbow, roll) = ArmReach.ArmTo(ArmReach.ToTrunk(pose, root.AffineInverse() * aim),
            left, new Vector3(left ? .27f : -.27f, -.18f, -.82f), ActorRig.Palm,
            forearm: ActorRig.Forearm + ActorRig.HandPadReach);
        pose = ArmReach.WithArm(pose, left, raise, outward, elbow, 1);
        return left ? pose with { ArmRollL = roll } : pose with { ArmRollR = roll };
    }

    private static float Window(float reach, float catchAt, float hold, float release, float frame) =>
        Mathf.SmoothStep(reach, catchAt, frame) * (1 - Mathf.SmoothStep(hold, release, frame));
}
