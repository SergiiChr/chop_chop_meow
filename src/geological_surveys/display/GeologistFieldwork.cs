using Godot;
using static ChopChopMeow.ModelKit;
using static ChopChopMeow.GeologistWalk;

namespace ChopChopMeow;

/// <summary>The geologist keeps a notebook in the left hand and a pencil in the right, even while walking.</summary>
internal sealed class GeologistFieldwork {
    private readonly Node3D notebook, pencil;
    private static readonly Vector3 Support = new(.133f, -.018f, -.022f);
    private const float Grip = .087f;

    internal Vector3 NotebookGrip => notebook.Transform * Support;
    internal Vector3 PencilGrip => pencil.Transform * (Vector3.Up * Grip);
    internal bool TipOnPage {
        get {
            var point = notebook.Transform.AffineInverse() * pencil.Position;
            return Mathf.Abs(point.X) < .135f && Mathf.Abs(point.Z) < .09f && Mathf.Abs(point.Y - .01f) < .003f;
        }
    }

    internal GeologistFieldwork(Node3D torso) {
        notebook = Pivot(torso, Vector3.Zero);
        var binding = Cloth("334f54");
        var page = Mat("fff1c9");
        Box(notebook, new(.294f, .013f, .20f), new(0, -.012f, 0), binding);
        foreach (int side in new[] { -1, 1 }) {
            Box(notebook, new(.133f, .016f, .18f), new(side * .069f, .002f, 0), page);
            for (int line = 0; line < 3; line++)
                Box(notebook, new(.085f - .01f * line, .002f, .004f), new(side * .071f, .011f, .06f - line * .027f), Mat("867354"));
        }
        pencil = Pivot(torso, Vector3.Zero);
        Post(pencil, .002f, .009f, .024f, Vector3.Zero, Mat("503020"), 6);
        Post(pencil, .01f, .01f, .179f, Vector3.Up * .024f, Mat("ffbb2d"), 6);
        Post(pencil, .011f, .011f, .026f, Vector3.Up * .203f, Mat("c33f33"), 6);
        notebook.Visible = pencil.Visible = false;
    }

    internal void Hide() => notebook.Visible = pencil.Visible = false;

    internal void Show(ActorRig rig, float time, int side, bool dusk, CombatReactions.Reaction reaction = default) {
        float walk = dusk ? 0 : time;
        var at = At(walk, side);
        var turn = new Basis(Vector3.Up, at.Yaw);
        rig.Root.Basis = turn;
        var left = Foot(walk, side, true, at, turn);
        var right = Foot(walk, side, false, at, turn);
        float duck = Mathf.SmoothStep(12.6f, 13.6f, walk) - Mathf.SmoothStep(20.55f, 21.35f, walk);
        float breath = Mathf.Sin(time * Mathf.Tau / 3);
        float bob = left.Origin.Y - right.Origin.Y;
        float height = Mathf.Min(Reach(left.Origin, true), Reach(right.Origin, false));
        float writing = Mathf.SmoothStep(.28f, .9f, time % 4) - Mathf.SmoothStep(2.63f, 3.35f, time % 4);
        writing *= 1 - duck;
        float look = Mathf.Sin(time * Mathf.Tau / 6) * (1 - writing) * (1 - duck);
        var pose = new Pose(Hips: Mathf.Min(height, .811f + .004f * breath) - .14f * duck,
            Lean: 3 + 6 * writing + 29 * duck + breath, Twist: 12 * look + 38 * bob,
            Sway: -39 * bob + 1.4f * breath, Head: 31 * writing + 6 * duck + 3 * breath);
        pose = reaction.Apply(pose, at.Yaw, freeHands: false);
        pose = TakeNotes(pose, time, writing, duck);
        rig.Show(pose, null, false);
        float lead = Mathf.AngleDifference(at.Yaw, At(walk + .22f, side).Yaw);
        rig.Head.RotateObjectLocal(Vector3.Up, .41f * look + .56f * lead);
        rig.PlaceBoot(true, left.Origin, left.Basis);
        rig.PlaceBoot(false, right.Origin, right.Basis);
    }

    private Pose TakeNotes(Pose pose, float time, float writing, float duck) {
        notebook.Visible = pencil.Visible = true;
        float beat = time * Mathf.Tau * 3;
        float tilt = -.49f - .18f * writing + .39f * duck;
        notebook.Transform = new Transform3D(new Basis(Vector3.Right, tilt),
            new(.047f, .293f + .08f * writing + .007f * Mathf.Sin(beat / 3), .361f - duck * .041f));
        // Each line crosses the page before the point lifts and returns for another line.
        float line = time % .75f / .75f;
        float stroke = Mathf.SmoothStep(0, .78f, line) - Mathf.SmoothStep(.78f, 1, line);
        float lift = Mathf.Sin(Mathf.Pi * Mathf.Clamp((line - .78f) / .22f, 0, 1));
        var tip = new Vector3(-.117f + .09f * stroke, .01f + .025f * lift, .022f * Mathf.Sin(beat) - .03f);
        tip = new Vector3(-.209f, .08f, -.02f).Lerp(tip, writing);
        var shaft = new Vector3(-.59f, .78f, -.21f + .08f * Mathf.Cos(beat) * writing).Normalized();
        pencil.Transform = new Transform3D(new Basis(new Quaternion(Vector3.Up, shaft)), notebook.Transform * tip);
        var (held, left) = ArmReach.WithHandAt(pose, true, NotebookGrip, new(.7f, -1, 0));
        var (both, right) = ArmReach.WithHandAt(held, false, PencilGrip, new(-.7f, -1, 0));
        return both with { ArmRollL = left, ArmRollR = right };
    }

    /// <summary>Leave a little bend in the longer leg when the feet are far apart.</summary>
    private static float Reach(Vector3 ankle, bool left) {
        const float length = ActorAnimation.Thigh + ActorAnimation.Shin - .005f;
        var delta = ankle - HumanShape.Standard.Hip(left);
        return delta.Y + Mathf.Sqrt(length * length - delta.X * delta.X - delta.Z * delta.Z);
    }

    /// <summary>Each foot plants at the middle of its support step. Only the swinging foot moves between contacts.</summary>
    private static Transform3D Foot(float time, int side, bool left, GeologistWalk at, Basis turn) {
        const float cycle = Step * 2;
        float stagger = left ? Step : 0;
        float last = Mathf.Floor((time - stagger) / cycle) * cycle + stagger;
        var from = At(last, side);
        var to = At(last + cycle, side);
        var foot = Vector2.Right * (left ? ActorAnimation.LegSide : -ActorAnimation.LegSide);
        var a = from.Offset + foot.Rotated(-from.Yaw);
        var b = to.Offset + foot.Rotated(-to.Yaw);
        float swing = Mathf.SmoothStep(.55f * Step, 1.45f * Step, time - last);
        float lift = Mathf.Min(.083f, a.DistanceTo(b) * .39f) * Mathf.Sin(swing * Mathf.Pi);
        float yaw = Mathf.LerpAngle(from.Yaw, to.Yaw, swing) - at.Yaw;
        var ankle = WorldView.To3(a.Lerp(b, swing) - at.Offset, ActorAnimation.AboveSole + lift);
        return new Transform3D(new Basis(Vector3.Up, yaw), turn.Transposed() * ankle);
    }
}
