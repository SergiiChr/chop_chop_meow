using Godot;

namespace ChopChopMeow;

/// <summary>
/// A player dragged feet first down a crawl by a wolf: their shoulders brace, roll toward the wall and give way while
/// the wolf keeps its grip on the boot.
/// The pose is made in a frame of its own, lying along z with the den ahead, for whoever draws it to turn into place.
/// </summary>
internal static class CaveDrag {
    internal const float Stride = .63f;
    /// <summary>Metres from the middle of a crawl to the wall a hand catches at.</summary>
    private const float HalfWidth = .4f;
    /// <summary>Metres a player dragged by the arm has their feet behind their head.</summary>
    private const float ByArmFeet = 1.35f;

    public static void Show(ActorRig rig, float z, float distance, float kick, bool feeding, bool lit) {
        float phase = Mathf.PosMod(distance / Stride, 1);
        float brace = feeding ? 0 : Window(.02f, .19f, .38f, .67f, phase);
        float wall = feeding || lit ? 0 : Window(.12f, .32f, .53f, .77f, phase);
        float give = feeding ? 0 : Window(.51f, .64f, .71f, .92f, phase);
        float twist = 17 * wall + 8 * brace - 10 * give;
        float heave = 6.4f * brace + 2.1f * wall - 7.8f * give;
        float shift = -.081f * wall + .051f * give - .017f * brace;
        float lift = .200f + .021f * brace + .010f * wall - .010f * give;
        var rotation = new Basis(Vector3.Up, Mathf.Pi + Mathf.DegToRad(3.2f * wall - 4 * give))
            * new Basis(Vector3.Right, Mathf.DegToRad(88 - heave)) * new Basis(Vector3.Up, Mathf.DegToRad(twist));
        var root = new Transform3D(rotation, new Vector3(shift, lift, z + .15f));
        var pose = new Pose(Hips: .80f, Head: 20 + 15 * brace - 12 * give, Twist: -15 * wall + 13 * give,
            Lean: 5 * give - 5 * brace, Sway: 9 * wall - 5 * brace, SwingL: 17 * kick,
            KneeL: 11 - 9 * kick, SwingR: 11 + 11 * give - 6 * brace, KneeR: 19 + 13 * wall, SplayR: 5);
        float anchor = z - phase * Stride;
        var near = new Vector3(.15f, .10f + .06f * give, z - 1.10f)
            .Lerp(new Vector3(.20f, .027f, anchor - 1.13f), brace);
        float handAt = anchor - 1.05f;
        var far = lit ? new Vector3(-.13f, .22f, z - 1.18f)
            : new Vector3(-.18f, .13f + .09f * give, z - 1.13f)
                .Lerp(new Vector3(-HalfWidth, .19f, handAt), wall);
        pose = ReachPad(pose, root, near, left: false);
        pose = ReachPad(pose, root, far, left: true);
        rig.Root.Transform = root;
        rig.Show(pose, null, false, lit: lit);
        rig.TipHead(10 * wall - 7 * give);
        if (lit) rig.AimHeldTorch(rotation.Inverse() * new Vector3(.17f, .34f, -.83f));
    }

    /// <summary>
    /// A player dragged head first by a wolf that has their right wrist: they lie on their front with that arm out to
    /// the wolf, and the free hand catches at the floor, is torn loose and catches again, or punches at the wolf's muzzle,
    /// <paramref name="punch"/> from 0 to 1 of the way out.
    /// </summary>
    public static void ShowByArm(ActorRig rig, float z, float distance, float punch, bool feeding, bool lit) {
        float phase = Mathf.PosMod(distance / Stride, 1);
        float brace = feeding ? 0 : Window(.02f, .19f, .38f, .67f, phase);
        float give = feeding ? 0 : Window(.51f, .64f, .71f, .92f, phase);
        float heave = 5.5f * brace - 6.5f * give;
        var rotation = new Basis(Vector3.Up, Mathf.DegToRad(4 * brace - 3.5f * give))
            * new Basis(Vector3.Right, Mathf.DegToRad(88 - heave)) * new Basis(Vector3.Up, Mathf.DegToRad(9 * brace - 7 * give - 6));
        // Their head is as far toward the wolf as it was on hands and knees; the rest of them trails behind it.
        z += CaveDens.HeadAhead;
        var root = new Transform3D(rotation, new Vector3(.04f * give - .02f * brace, .200f + .02f * brace - .01f * give, z - ByArmFeet));
        var pose = new Pose(Hips: .80f, Head: -34 - 9 * brace + 8 * give, Twist: 8 - 11 * brace + 9 * give,
            Lean: -4 * brace, Sway: 5 * give, SwingL: 7 + 12 * give, KneeL: 16 + 22 * brace,
            SwingR: 3 + 6 * brace, KneeR: 12 + 24 * give, SplayL: 6, SplayR: 5);
        var held = new Vector3(-.06f, .17f + .02f * give, z + .46f);
        float anchor = z + .34f - phase * Stride;
        var free = lit ? new Vector3(.21f, .25f, z + .22f)
            : new Vector3(.25f, .12f + .08f * give, z + .24f).Lerp(new Vector3(.28f, .03f, anchor), brace)
                .Lerp(new Vector3(.03f, .25f, z + .52f), punch);
        pose = ReachPad(pose, root, held, left: false);
        pose = ReachPad(pose, root, free, left: true);
        rig.Root.Transform = root;
        rig.Show(pose, null, false, lit: lit);
        rig.TipHead(6 * give - 5 * brace);
        if (lit) rig.AimHeldTorch(rotation.Inverse() * new Vector3(.25f, .52f, .58f));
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
