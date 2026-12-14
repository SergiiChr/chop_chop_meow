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
        (stride, sole, lift, hockHeight) = deer ? (.93f, .048f, .115f, .127f) : (.68f, .054f, .087f, .097f);
        (front, back, across) = deer ? (.274f, -.347f, .116f) : (.265f, -.348f, .146f);
        torso = Pivot(Root, Vector3.Zero);
        head = WildlifeShape.Build(torso, deer, antlers);
        var hide = Mat(deer ? "9a6842" : "4f3830");
        var cannon = Mat(deer ? "765338" : "423029");
        var hoof = Mat(deer ? "35271e" : "292025");
        for (int i = 0; i < legs.Length; i++) {
            bool hind = i >= 2;
            float hipHeight = deer ? .79f : hind ? .465f : .52f;
            var hip = new Vector3(i % 2 == 0 ? across : -across, hipHeight, hind ? back : front);
            var lengths = deer ? hind ? new Vector2(.371f, .344f) : new Vector2(.336f, .317f)
                : hind ? new Vector2(.216f, .202f) : new Vector2(.236f, .201f);
            var thigh = Cylinder(Root, deer ? .025f : .035f, deer ? hind ? .069f : .051f : .072f, 1,
                Vector3.Zero, hide, sides: 8);
            var shank = Cylinder(Root, deer ? .019f : .031f, deer ? .027f : .042f, 1,
                Vector3.Zero, cannon, sides: 8);
            var pastern = Cylinder(Root, deer ? .018f : .027f, deer ? .021f : .034f, 1,
                Vector3.Zero, cannon, sides: 7);
            var toe = Pivot(Root, Vector3.Zero);
            float width = deer ? .024f : .037f;
            // A narrow split runs down the middle, but each half rests on the same flat sole.
            Box(toe, new Vector3(width, sole, .072f), new Vector3((width + .004f) / 2, sole / 2, .009f), hoof);
            Box(toe, new Vector3(width, sole, .072f), new Vector3(-(width + .004f) / 2, sole / 2, .009f), hoof);
            legs[i] = new(hip, lengths.X, lengths.Y, thigh, shank, pastern, toe);
        }
    }

    public void Show(Vector2 position, Vector2 heading, double distance, float walking = 1, float browsing = 0, DeerPose pose = default) {
        var right = new Vector2(heading.Y, -heading.X);
        float ground = height(position);
        Root.Transform = new Transform3D(new Basis(WorldView.To3(right), Vector3.Up, WorldView.To3(heading)),
            WorldView.To3(position, ground));
        float n = height(position + heading * front);
        float s = height(position + heading * back);
        float e = height(position + right * across);
        float w = height(position - right * across);
        float steps = (float)(distance % (stride * 4)) / stride;
        float bounce = MathF.Sin(steps * MathF.Tau * 2);
        torso.Position = Vector3.Up * ((n + s) * .5f - ground + .013f * bounce * walking - .10f * browsing);
        const float boundStride = 2.55f, boundDuty = .39f;
        float boundPhase = (float)(distance % boundStride) / boundStride;
        float flight = Mathf.Clamp((boundPhase - boundDuty) / (1 - boundDuty), 0, 1);
        float airborne = 4 * flight * (1 - flight);
        float bound = pose.Run * walking;
        Basis slope = Basis.Identity;
        if (footAt == null) {
            slope = GroundBasis((n - s) / (front - back), (e - w) / (across * 2));
            var tilt = new Basis(Vector3.Right, .22f * browsing + pose.Pitch - .61f * pose.Rear);
            torso.Basis = slope * tilt;
            torso.Position -= slope.Y * (.07f * (1 - slope.Y.Y));
            var plantedHind = new Vector3(0, .08f, back);
            if (pose.Rear > 0) torso.Position += slope * (plantedHind - tilt * plantedHind);
            torso.Position += slope.Y * ((.21f * airborne - .06f) * bound - .07f * pose.Pitch);
        } else {
            torso.Rotation = new Vector3(-MathF.Atan2(n - s, front - back), 0, MathF.Atan2(e - w, across * 2));
        }
        head.Rotation = new Vector3((deer ? .042f : .065f) * bounce * walking + .66f * browsing + pose.Head,
            (deer ? .1f : .064f) * walking * MathF.Sin(steps * MathF.Tau * .25f), 0);
        var toAnimal = Root.Transform.AffineInverse();
        float boundStep = Mathf.Lerp(-.46f, .46f, Mathf.SmoothStep(0, 1, flight));
        if (boundPhase < boundDuty) boundStep = Mathf.Lerp(.46f, -.46f, boundPhase / boundDuty);
        for (int i = 0; i < legs.Length; i++)
            PlaceLeg(i, distance, position, heading, right, walking, slope, toAnimal, pose, bound, boundStep, airborne);
        if (pose.Fall > 0) {
            var turn = new Basis(Vector3.Back, pose.Fall * 1.54f);
            var chest = Vector3.Up * .87f;
            Root.Position += Root.Basis * (slope * (chest - turn * chest)) - Vector3.Up * (.61f * pose.Fall);
            Root.Basis *= slope * turn;
        }
    }

    private void PlaceLeg(int i, double distance, Vector2 position, Vector2 heading, Vector2 right,
        float walking, Basis slope, Transform3D toAnimal, DeerPose pose, float bound, float boundStep, float airborne) {
        var leg = legs[i];
        bool hind = i >= 2;
        // Left hind, left front, right hind, right front. The middle of stance is under the hip or shoulder.
        double offset = i switch { 0 => 0, 1 => .5, 2 => .75, _ => .25 };
        double cycles = distance / stride + offset;
        double cycle = Math.Floor(cycles);
        float phase = (float)(cycles - cycle);
        double center = (cycle - offset + Duty / 2) * stride + leg.Hip.Z;
        var (at, forward) = FootAt(center);
        float raised = 0;
        if (phase > Duty) {
            float swing = (phase - Duty) / (1 - Duty);
            var (next, nextForward) = FootAt(center + stride);
            float ease = Mathf.SmoothStep(0, 1, swing);
            at = at.Lerp(next, ease); forward = forward.Lerp(nextForward, ease).Normalized();
            raised = lift * MathF.Pow(MathF.Sin(swing * MathF.PI), 1.4f);
        }
        if (walking < 1) at = FootAt(distance + leg.Hip.Z).Position.Lerp(at, walking);
        raised *= walking;
        if (bound > 0) {
            at = at.Lerp(FootAt(distance + leg.Hip.Z + boundStep).Position, bound);
            raised = Mathf.Lerp(raised, .29f * airborne, bound);
        }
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
        var hip = torso.Transform * leg.Hip;
        if (!hind && pose.Rear > 0) {
            // The hind hooves bear the weight while the front pair folds, then strikes out.
            var folded = new Vector3(0, -.33f, .10f);
            var extended = new Vector3(0, -.08f, .70f);
            leg.Hoof.Position = leg.Hoof.Position.Lerp(hip + folded.Lerp(extended, pose.Kick), pose.Rear);
            leg.Hoof.Basis *= new Basis(Vector3.Right, -1.12f * pose.Kick);
        }
        if (pose.Fall > 0)
            leg.Hoof.Position = leg.Hoof.Position.Lerp(hip + new Vector3(0, -.36f, hind ? -.31f : .22f), pose.Fall);
        var ankle = leg.Hoof.Transform * (Vector3.Up * sole);
        var hock = ankle + slope * new Vector3(0, hockHeight, hind ? -.048f : -.012f);
        var down = hock - hip;
        float length = down.Length();
        var direction = down / length;
        var bend = slope * (hind ? Vector3.Back : Vector3.Forward);
        bend = (bend - direction * direction.Dot(bend)).Normalized();
        float along = (leg.Upper * leg.Upper - leg.Shin * leg.Shin + length * length) / (length * 2);
        float flex = MathF.Sqrt(MathF.Max(0, leg.Upper * leg.Upper - along * along));
        var knee = hip + direction * along + bend * flex;
        SetSegment(leg.Thigh, hip, knee);
        SetSegment(leg.Shank, knee, hock);
        SetSegment(leg.Pastern, hock, ankle);

        (Vector2 Position, Vector2 Heading) FootAt(double along) {
            if (footAt != null) return footAt(along, leg.Hip.X);
            // A stride on a slope covers less ground on the map. The hooves still span the same distance on the rock.
            var contact = slope * new Vector3(leg.Hip.X, 0, (float)(along - distance));
            return (position + heading * contact.Z + right * contact.X, heading);
        }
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
