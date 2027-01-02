using Godot;

namespace ChopChopMeow;

/// <summary>The right hand works the door and the left brings the rake from the jamb. Both pull the blade across the sill.</summary>
internal static class CokeRakingMotion {
    internal static readonly Vector3 Hinge = new(1.87f, 0, -.435f);
    internal static readonly Vector3 Handle = new(.024f, .464f, .624f);
    internal static readonly Transform3D Rest = Shaft(new(1.98f, .016f, .57f), new(.035f, 1, 0));
    private static readonly Transform3D Lift = Shaft(new(1.98f, .24f, .149f), new(.51f, .7f, -.32f));
    private static readonly Transform3D Reach = Shaft(new(1.48f, .189f, .075f), new(.84f, .56f, -.087f));
    private static readonly Transform3D Drawn = Shaft(new(1.97f, .19f, .072f), new(.57f, .81f, -.107f));

    private static Transform3D Shaft(Vector3 blade, Vector3 along) {
        var up = along.Normalized();
        var edge = up.Cross(Vector3.Back).Normalized();
        return new Transform3D(new Basis(edge, up, edge.Cross(up)), blade);
    }

    internal static (Transform3D Root, Pose Body, Basis Door, Transform3D Rake) Stroke(float p, float ground) {
        float open = Mathf.SmoothStep(.12f, .25f, p) - Mathf.SmoothStep(.765f, .894f, p);
        var door = new Basis(Vector3.Up, open * 1.245f);
        float take = Mathf.SmoothStep(.34f, .475f, p);
        float pull = Mathf.SmoothStep(.48f, .657f, p);
        float park = Mathf.SmoothStep(.66f, .77f, p);
        float lift = Mathf.SmoothStep(.24f, .36f, p) - Mathf.SmoothStep(.661f, .774f, p);
        float insert = Mathf.SmoothStep(.354f, .477f, p);
        var rake = Rest.InterpolateWith(Lift, lift).InterpolateWith(Reach, insert).InterpolateWith(Drawn, pull).InterpolateWith(Rest, park);
        rake.Origin.Y += .117f * Mathf.Sin(insert * Mathf.Pi) + .05f * Mathf.Sin(park * Mathf.Pi);
        float change = Mathf.Sin(lift * Mathf.Pi);
        float back = open - take + pull;
        var root = new Transform3D(new Basis(Vector3.Up, -Mathf.Pi / 2), WorldView.To3(CokeOvenWindow.Stand, ground));
        var pose = new Pose(Lean: 56 - 15 * back - 18 * change, Hips: .5f + .043f * back + .085f * change - ground, Head: -7,
            Twist: 5 - 42 * open + 32 * (take - park) + 13 * change) { HipShift = .032f - .096f * back + .038f * change - .12f * Mathf.Sin(open * Mathf.Pi) };
        pose = ActorAnimation.OnFeet(pose, .105f, -.328f);
        float grip = Mathf.SmoothStep(.246f, .368f, p) - Mathf.SmoothStep(.666f, .774f, p);
        var handle = Hinge + door * Handle;
        var left = rake * (Vector3.Up * .579f);
        var right = handle.Lerp(rake * (Vector3.Up * .803f), grip);
        right.Z -= .12f * Mathf.Sin(grip * Mathf.Pi);
        var local = root.AffineInverse();
        var behind = ArmReach.TrunkBasis(pose).Inverse();
        // Let the leading elbow drop beside the shaft once both hands have taken the weight.
        float draw = Mathf.SmoothStep(.295f, .404f, p) - Mathf.SmoothStep(.65f, .754f, p);
        var guide = new Vector3(1, -.34f, -.95f).Lerp(new Vector3(1, -1.5f, 2.5f), draw);
        (pose, float rollL) = ArmReach.WithHandAt(pose, true, ArmReach.ToTrunk(pose, local * left), behind * guide);
        (pose, float rollR) = ArmReach.WithHandAt(pose, false, ArmReach.ToTrunk(pose, local * right), behind * new Vector3(-1, -.21f, -2.3f));
        return (root, pose with { ArmRollL = rollL, ArmRollR = rollR }, door, rake);
    }

    /// <summary>Each loose piece leaves the lip in turn and drops onto the paving stone outside.</summary>
    internal static Transform3D Piece(int i, float p) {
        float draw = Mathf.SmoothStep(.48f, .657f, p);
        float time = Mathf.Max(0, (p - .588f - .017f * i) * CokeOvenWindow.Seconds);
        float drop = Mathf.Min(.09f, 4.905f * time * time);
        float roll = Mathf.Min(time, .26f);
        var center = new Vector3(1.61f + .49f * draw + .16f * roll, .205f - drop, .047f + (i - 1) * (.15f + .22f * roll));
        return new Transform3D(Basis.FromEuler(new Vector3(i * roll, i * 1.6f, -roll * 10)), center);
    }
}
