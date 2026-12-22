using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Poses deer and boars against the ground with a four-beat walk.</summary>
internal sealed class WildlifeModel {
    private const float Duty = .63f;
    private readonly record struct Leg(Vector3 Hip, float Upper, float Shin, MeshInstance3D Thigh,
        MeshInstance3D Shank, MeshInstance3D Pastern, Node3D Hoof);

    public Node3D Root { get; } = new();
    private readonly Node3D torso, head;
    private readonly Node3D? neck, jaw;
    private readonly Skeleton3D? neckSkin;
    private readonly Leg[] legs = new Leg[4];
    private readonly bool deer;
    private readonly float stride, sole, lift, hockHeight;
    private readonly float front, back, across;

    private readonly Func<Vector2, float> height;
    private readonly Func<double, float, (Vector2 Position, Vector2 Heading)>? footAt;

    public WildlifeModel(WildlifeKind kind, bool antlers, Func<Vector2, float> height,
        Func<double, float, (Vector2 Position, Vector2 Heading)>? footAt = null) {
        this.height = height;
        this.footAt = footAt;
        deer = kind == WildlifeKind.Deer;
        float size = deer && !antlers ? .92f : 1;
        (stride, sole, lift, hockHeight) = deer ? (.93f * size, .052f * size, .116f * size, .137f * size) : (.68f, .054f, .087f, .097f);
        (front, back, across) = deer ? (.288f * size, -.432f * size, .145f * size) : (.265f, -.348f, .146f);
        torso = Pivot(Root, Vector3.Zero);
        (head, neck, jaw, neckSkin) = WildlifeShape.Build(torso, deer, antlers);
        var hide = Mat(deer ? "86614a" : "4f3830");
        var cannon = Mat(deer ? "624939" : "423029");
        var hoof = Mat(deer ? "35271e" : "292025");
        for (int i = 0; i < legs.Length; i++) {
            bool hind = i >= 2;
            float hipHeight = deer ? (hind ? .925f : .893f) * size : hind ? .465f : .52f;
            var hip = new Vector3(i % 2 == 0 ? across : -across, hipHeight, hind ? back : front);
            var lengths = deer ? (hind ? new Vector2(.398f, .377f) : new Vector2(.33f, .385f)) * size
                : hind ? new Vector2(.216f, .202f) : new Vector2(.236f, .201f);
            var thigh = Cylinder(Root, deer ? .036f * size : .035f, deer ? (hind ? .107f : .078f) * size : .072f, 1,
                Vector3.Zero, hide, sides: 8);
            var shank = Cylinder(Root, deer ? .024f * size : .031f, deer ? .041f * size : .042f, 1,
                Vector3.Zero, hide, sides: 8);
            var pastern = Cylinder(Root, deer ? .019f * size : .027f, deer ? .027f * size : .034f, 1,
                Vector3.Zero, cannon, sides: 7);
            var toe = Pivot(Root, Vector3.Zero);
            float width = deer ? .026f * size : .037f;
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

    public void Show(Vector2 position, Vector2 heading, double distance, float walking = 1, float browse = -1, float strideScale = 1) {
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
        float pitch = -MathF.Atan(grade), roll = MathF.Atan(crossGrade);
        if (deer) {
            // The hooves follow the ground while the deer's weight stays over them.
            pitch = Math.Clamp(pitch * .59f, -.27f, .27f);
            roll = Math.Clamp(roll * .32f, -.14f, .14f);
        }
        torso.Rotation = new Vector3(pitch + .05f * lean, 0, roll);
        torso.Position = new Vector3(0, (n + s) * .5f - ground + .013f * bounce * walking - .024f * lean, .037f * lean);
        if (neck != null && jaw != null && neckSkin != null) {
            neck.Rotation = new Vector3(pose.Neck - pitch * .27f + .024f * bounce * walking, pose.Yaw, 0);
            neckSkin.SetBonePoseRotation(1, neck.Quaternion);
            jaw.Rotation = new Vector3(pose.Jaw, 0, .04f * pose.Jaw);
        }
        float watchFooting = (1 - strideScale) * .43f * walking;
        head.Rotation = new Vector3(pose.Head + watchFooting + (deer ? .046f : .065f) * bounce * walking - (deer ? pitch * .30f : 0),
            (deer ? .075f : .064f) * walking * MathF.Sin(steps * MathF.Tau * .25f), 0);

        var toAnimal = Root.Transform.AffineInverse();
        var strideDirection = footAt == null ? new Vector3(0, grade, 1).Normalized() : Vector3.Back;
        float climb = deer ? Mathf.SmoothStep(.34f, .77f, grade) : 0;
        Span<(Vector3 Ankle, Vector3 Hock)> contacts = stackalloc (Vector3, Vector3)[4];
        for (int i = 0; i < legs.Length; i++)
            contacts[i] = PlaceHoof(i, distance, position, heading, right, walking, strideDirection.Z, strideScale, climb, toAnimal);
        if (deer) {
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
        }
        for (int i = 0; i < legs.Length; i++) BendLeg(i, contacts[i].Ankle, contacts[i].Hock);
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
        Vector2 right, float walking, float projectedStride, float strideScale, float climb, Transform3D toAnimal) {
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
        var (at, forward) = FootAt(center);
        float raised = 0;
        if (phase > duty) {
            float swing = (phase - duty) / (1 - duty);
            var (next, nextForward) = FootAt(center + stride);
            float ease = Mathf.SmoothStep(0, 1, swing);
            at = at.Lerp(next, ease); forward = forward.Lerp(nextForward, ease).Normalized();
            raised = lift * MathF.Pow(MathF.Sin(swing * MathF.PI), 1.4f);
        }
        if (walking < 1) at = FootAt(distance + leg.Hip.Z).Position.Lerp(at, walking);
        raised *= walking * (strideScale + (hind ? .35f : .68f) * climb);
        leg.Hoof.Position = toAnimal * WorldView.To3(at, height(at) + raised);
        float rise = height(at + forward * .035f) - height(at - forward * .035f);
        float tilt = -.20f * raised / lift;
        if (footAt == null) {
            float crossRise = height(at + right * .025f) - height(at - right * .025f);
            leg.Hoof.Basis = GroundBasis(rise / .07f, crossRise / .05f) * new Basis(Vector3.Right, tilt);
        } else {
            var facing = toAnimal.Basis * WorldView.To3(forward);
            leg.Hoof.Rotation = new Vector3(MathF.Atan2(-rise, .07f) + tilt, MathF.Atan2(facing.X, facing.Z), 0);
        }
        var ankle = leg.Hoof.Transform * (Vector3.Up * sole);
        float setback = deer ? (hind ? -.064f : -.015f) : (hind ? -.048f : -.012f);
        var hock = ankle + new Vector3(0, hockHeight, setback);
        return (ankle, hock);

        (Vector2 Position, Vector2 Heading) FootAt(double along) {
            if (footAt != null) return footAt(along, leg.Hip.X);
            // Measure the stride on the rock, keeping the middle of stance under the leg.
            float z = leg.Hip.Z + (float)(along - distance - leg.Hip.Z) * projectedStride * strideScale;
            return (position + heading * z + right * leg.Hip.X, heading);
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
