using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Poses a valley deer against the ground and animates its browsing.</summary>
internal sealed class ValleyDeerModel {
    private const float Duty = .63f;
    private readonly record struct Leg(Vector3 Hip, float Upper, float Shin, MeshInstance3D Thigh,
        MeshInstance3D Shank, MeshInstance3D Pastern, Node3D Hoof);

    public Node3D Root { get; } = new();
    private readonly Node3D torso, head, neck, jaw;
    private readonly Skeleton3D neckSkin;
    private readonly Leg[] legs = new Leg[4];
    private readonly float size, stride, sole, lift, hockHeight;
    private readonly float front, back, across;

    private readonly Func<Vector2, float> height;
    private Vector3 headAtRest, neckAtRest;

    // The neck moves the whole rack, with the rest of the turn at the base of the skull.
    private static Vector3 NeckTurn(Vector3 rack) => rack * new Vector3(.45f, .65f, .25f);

    internal (Vector3 Current, Vector3 Release) ImpaleTine {
        get {
            var tip = ValleyDeerShape.ImpaleTip;
            var rack = DeerPose.ImpaleShake(DeerDefense.ImpaleRelease);
            var turn = NeckTurn(rack);
            var release = Basis.FromEuler(neckAtRest + turn) * (head.Position + Basis.FromEuler(headAtRest + rack - turn) * tip);
            return (head.GlobalTransform * tip, neck.GetParent<Node3D>().GlobalTransform * release);
        }
    }

    public ValleyDeerModel(bool antlers, Func<Vector2, float> height) {
        this.height = height;
        size = antlers ? 1 : DeerBody.HindSize;
        (stride, sole, lift, hockHeight) = (.93f * size, .052f * size, .116f * size, .137f * size);
        (front, back, across) = (.288f * size, -.432f * size, .145f * size);
        torso = Pivot(Root, Vector3.Zero);
        (head, neck, jaw, neckSkin) = ValleyDeerShape.Build(torso, antlers);
        var hide = Mat("86614a");
        var cannon = Mat("624939");
        var hoof = Mat("35271e");
        for (int i = 0; i < legs.Length; i++) {
            bool hind = i >= 2;
            float hipHeight = (hind ? .925f : .893f) * size;
            var hip = new Vector3(i % 2 == 0 ? across : -across, hipHeight, hind ? back : front);
            var lengths = (hind ? new Vector2(.398f, .377f) : new Vector2(.33f, .385f)) * size;
            var thigh = Cylinder(Root, .036f * size, (hind ? .107f : .078f) * size, 1,
                Vector3.Zero, hide, sides: 8);
            var shank = Cylinder(Root, .024f * size, .041f * size, 1,
                Vector3.Zero, hide, sides: 8);
            var pastern = Cylinder(Root, .019f * size, .027f * size, 1,
                Vector3.Zero, cannon, sides: 7);
            var toe = Pivot(Root, Vector3.Zero);
            float width = .026f * size;
            // A narrow split runs down the middle, but each half rests on the same flat sole.
            Box(toe, new Vector3(width, sole, .072f), new Vector3((width + .004f) / 2, sole / 2, .009f), hoof);
            Box(toe, new Vector3(width, sole, .072f), new Vector3(-(width + .004f) / 2, sole / 2, .009f), hoof);
            legs[i] = new(hip, lengths.X, lengths.Y, thigh, shank, pastern, toe);
        }
    }

    private readonly record struct BrowsePose(float At, float Neck, float Head, float Yaw, float Jaw);
    private static readonly BrowsePose[] Browsing = [
        new(0, 0, 0, 0, 0),
        new(.13f, .73f, -.58f, -.08f, 0),
        new(.26f, 1.37f, -.78f, -.08f, .16f),
        new(.34f, 1.45f, -.86f, -.065f, .02f),
        new(.45f, 1.03f, -.82f, -.055f, 0),
        new(.57f, .98f, -.80f, .03f, 0),
        new(.66f, 1.39f, -.76f, .11f, .15f),
        new(.75f, 1.45f, -.87f, .09f, .025f),
        new(.87f, .9f, -.73f, .045f, 0),
        new(1, 0, 0, 0, 0),
    ];

    public void Show(Vector2 position, Vector2 heading, double distance, float walking = 1, float browse = -1,
        float strideScale = 1, DeerPose defense = default) {
        var right = new Vector2(heading.Y, -heading.X);
        float ground = height(position);
        Root.Transform = new Transform3D(new Basis(WorldView.To3(right), Vector3.Up, WorldView.To3(heading)),
            WorldView.To3(position, ground));
        float n = height(position + heading * front);
        float s = height(position + heading * back);
        float e = height(position + right * across);
        float w = height(position - right * across);
        float grade = (n - s) / (front - back), crossGrade = (e - w) / (across * 2);
        float steps = (float)(distance % (stride * 4)) / stride;
        float bounce = MathF.Sin(steps * MathF.Tau * 2);
        var pose = browse < 0 ? default : PoseBrowsing(browse);
        float lean = pose.Neck / 1.45f;
        // The hooves follow the ground while the deer's weight stays over them.
        float pitch = Math.Clamp(-MathF.Atan(grade) * .59f, -.27f, .27f);
        float roll = Math.Clamp(MathF.Atan(crossGrade) * .32f, -.14f, .14f);
        float actionPitch = defense.Pitch - .61f * defense.Rear;
        torso.Rotation = new Vector3(pitch + .05f * lean + actionPitch, 0, roll);
        torso.Position = new Vector3(0, (n + s) * .5f - ground + .013f * bounce * walking - .024f * lean, .037f * lean);
        torso.Position += Vector3.Left * (.048f * defense.StampLift);
        if (defense.Rear > 0) {
            var plantedHind = new Vector3(0, .08f, back);
            torso.Position += plantedHind - new Basis(Vector3.Right, actionPitch) * plantedHind;
        }
        const float boundStride = 2.55f, duty = .39f;
        float phase = (float)(distance % boundStride) / boundStride;
        float flight = Mathf.Clamp((phase - duty) / (1 - duty), 0, 1);
        float air = 4 * flight * (1 - flight), run = defense.Run * walking;
        float boundStep = phase < duty ? Mathf.Lerp(.46f, -.46f, phase / duty) : Mathf.Lerp(-.46f, .46f, Mathf.SmoothStep(0, 1, flight));
        torso.Position += Vector3.Up * ((.21f * air - .06f) * run - .07f * defense.Pitch);
        neckAtRest = new Vector3(pose.Neck + defense.Neck - pitch * .27f + .024f * bounce * walking, pose.Yaw, 0);
        var neckTurn = NeckTurn(defense.Rack);
        neck.Rotation = neckAtRest + neckTurn;
        neckSkin.SetBonePoseRotation(1, neck.Quaternion);
        jaw.Rotation = new Vector3(pose.Jaw, 0, .04f * pose.Jaw);
        float watchFooting = (1 - strideScale) * .43f * walking;
        headAtRest = new Vector3(pose.Head + defense.Head + watchFooting + .046f * bounce * walking - pitch * .30f,
            .075f * walking * MathF.Sin(steps * MathF.Tau * .25f), 0);
        head.Rotation = headAtRest + defense.Rack - neckTurn;

        var toAnimal = Root.Transform.AffineInverse();
        var strideDirection = new Vector3(0, grade, 1).Normalized();
        float climb = Mathf.SmoothStep(.34f, .77f, grade);
        Span<(Vector3 Ankle, Vector3 Hock)> contacts = stackalloc (Vector3, Vector3)[4];
        for (int i = 0; i < legs.Length; i++)
            contacts[i] = PlaceHoof(i, distance, position, heading, right, walking, strideDirection.Z, strideScale, climb, toAnimal,
                defense, run, boundStep, air);
        var hips = torso.Transform;
        float support = torso.Position.Y;
        for (int i = 0; i < legs.Length; i++) {
            var leg = legs[i];
            var hip = hips * leg.Hip;
            var hock = contacts[i].Hock;
            float reach = leg.Upper + leg.Shin - .006f;
            float span = new Vector2(hock.X - hip.X, hock.Z - hip.Z).LengthSquared();
            float rise = MathF.Sqrt(Math.Max(0, reach * reach - span));
            support = Math.Min(support, torso.Position.Y + hock.Y - hip.Y + rise);
        }
        torso.Position = torso.Position with { Y = support };
        for (int i = 0; i < legs.Length; i++) BendLeg(i, contacts[i].Ankle, contacts[i].Hock);
        if (defense.Fall > 0) {
            var turn = new Basis(Vector3.Back, defense.Fall * 1.54f);
            var chest = Vector3.Up * (.96f * size);
            Root.Position += Root.Basis * (chest - turn * chest) - Vector3.Up * (.69f * size * defense.Fall);
            Root.Basis *= turn;
        }
    }

    private static BrowsePose PoseBrowsing(float time) {
        int next = 1;
        while (next < Browsing.Length - 1 && time > Browsing[next].At) next++;
        var a = Browsing[next - 1];
        var b = Browsing[next];
        float blend = Mathf.SmoothStep(a.At, b.At, time);
        float chew = (MathF.Sin(time * 70) + 1) * .5f;
        float chewing = Mathf.SmoothStep(.36f, .45f, time) * (1 - Mathf.SmoothStep(.55f, .64f, time)) +
            Mathf.SmoothStep(.76f, .84f, time) * (1 - Mathf.SmoothStep(.94f, 1, time));
        return new BrowsePose(time, Mathf.Lerp(a.Neck, b.Neck, blend), Mathf.Lerp(a.Head, b.Head, blend),
            Mathf.Lerp(a.Yaw, b.Yaw, blend), Mathf.Lerp(a.Jaw, b.Jaw, blend) + chew * chewing * .135f);
    }

    private (Vector3 Ankle, Vector3 Hock) PlaceHoof(int i, double distance, Vector2 position, Vector2 heading,
        Vector2 right, float walking, float projectedStride, float strideScale, float climb, Transform3D toAnimal,
        DeerPose defense, float run, float boundStep, float air) {
        var leg = legs[i];
        bool hind = i >= 2;
        // Left hind, left front, right hind, right front. The middle of stance is under the hip or shoulder.
        double offset = i switch { 0 => 0, 1 => .5, 2 => .75, _ => .25 };
        double cycles = distance / stride + offset;
        double cycle = Math.Floor(cycles);
        float phase = (float)(cycles - cycle);
        // On a ledge each hoof stays planted longer while the others find their footing.
        float duty = Duty + (1 - strideScale) * .41f;
        double center = (cycle - offset + duty / 2) * stride + leg.Hip.Z;
        var at = FootAt(center);
        float raised = 0;
        if (phase > duty) {
            float swing = (phase - duty) / (1 - duty);
            var next = FootAt(center + stride);
            float ease = Mathf.SmoothStep(0, 1, swing);
            at = at.Lerp(next, ease);
            raised = lift * MathF.Pow(MathF.Sin(swing * MathF.PI), 1.4f);
        }
        if (walking < 1) at = FootAt(distance + leg.Hip.Z).Lerp(at, walking);
        raised *= walking * (strideScale + (hind ? .35f : .68f) * climb);
        if (run > 0) {
            at = at.Lerp(FootAt(distance + leg.Hip.Z + boundStep), run);
            raised = Mathf.Lerp(raised, .29f * air, run);
        }
        if (i == 0) {
            at += heading * (.17f * size * defense.StampReach * (1 - run));
            raised += .24f * size * defense.StampLift;
        }
        leg.Hoof.Position = toAnimal * WorldView.To3(at, height(at) + raised);
        float rise = height(at + heading * .035f) - height(at - heading * .035f);
        float crossRise = height(at + right * .025f) - height(at - right * .025f);
        float tilt = -.20f * raised / lift;
        leg.Hoof.Basis = GroundBasis(rise / .07f, crossRise / .05f) * new Basis(Vector3.Right, tilt);
        if (!hind && defense.Rear > 0) {
            var folded = new Vector3(0, -.34f, .14f);
            var extended = new Vector3(0, -.08f, .72f);
            leg.Hoof.Position = leg.Hoof.Position.Lerp(torso.Transform * leg.Hip + folded.Lerp(extended, defense.Kick) * size, defense.Rear);
            leg.Hoof.Basis *= new Basis(Vector3.Right, -1.12f * defense.Kick);
        }
        if (defense.Fall > 0)
            leg.Hoof.Position = leg.Hoof.Position.Lerp(torso.Transform * leg.Hip + new Vector3(0, -.40f, hind ? -.31f : .22f) * size, defense.Fall);
        var ankle = leg.Hoof.Transform * (Vector3.Up * sole);
        float setback = hind ? -.064f : -.015f;
        var hock = ankle + new Vector3(0, hockHeight, setback);
        return (ankle, hock);

        Vector2 FootAt(double along) {
            // Measure the stride on the rock, keeping the middle of stance under the leg.
            float z = leg.Hip.Z + (float)(along - distance - leg.Hip.Z) * projectedStride * strideScale;
            return position + heading * z + right * leg.Hip.X;
        }
    }

    private void BendLeg(int i, Vector3 ankle, Vector3 hock) {
        var leg = legs[i];
        var hip = torso.Transform * leg.Hip;
        var down = hock - hip;
        float length = down.Length();
        var direction = down / length;
        var bend = i >= 2 ? Vector3.Back : Vector3.Forward;
        bend = (bend - direction * direction.Dot(bend)).Normalized();
        float along = (leg.Upper * leg.Upper - leg.Shin * leg.Shin + length * length) / (length * 2);
        float flex = MathF.Sqrt(MathF.Max(0, leg.Upper * leg.Upper - along * along));
        var knee = hip + direction * along + bend * flex;
        SetSegment(leg.Thigh, hip, knee);
        SetSegment(leg.Shank, knee, hock);
        SetSegment(leg.Pastern, hock, ankle);
    }

    private static Basis GroundBasis(float forwardGrade, float acrossGrade) {
        var forward = new Vector3(0, forwardGrade, 1).Normalized();
        var normal = forward.Cross(new Vector3(1, acrossGrade, 0)).Normalized();
        return new Basis(normal.Cross(forward), normal, forward);
    }

    private static void SetSegment(Node3D limb, Vector3 high, Vector3 low) {
        var up = high - low;
        float length = up.Length();
        up /= length;
        var across = up.Cross(Vector3.Back).Normalized();
        if (across.LengthSquared() < .25f) across = up.Cross(Vector3.Right).Normalized();
        var basis = new Basis(across, up * (length + .011f), across.Cross(up));
        limb.Transform = new Transform3D(basis, (high + low) * .5f);
    }
}
