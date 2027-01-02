using System;
using Godot;
using static ChopChopMeow.BeehiveCokeOven;
using static ChopChopMeow.BeehiveCokeOvenProp;

namespace ChopChopMeow;

/// <summary>The loader faces +Z. The origin is at ground level under the middle of the hatch.</summary>
internal static class CokeOvenMotion {
    internal const float Impact = .35f;
    internal const float FirstPieceLands = .55f, PourEnds = .75f;
    private const float Release = .15f, TipAngle = 1.04f;
    internal static readonly Vector3 LeftGrip = new(.19f, 0, -.119f), RightGrip = new(-.19f, 0, -.119f);
    internal static readonly Transform3D Tipped = new(new Basis(Vector3.Right, TipAngle), new Vector3(0, HatchHeight + .74f, -.055f));

    private static readonly (Transform3D Root, Pose Body, Transform3D Pan) Pour = Load(PourAt, 0);

    /// <summary>One foot bears the weight until the other has landed. On the way down the loader backs down the same treads.</summary>
    internal static (Transform3D Root, Pose Body, Transform3D Pan) Load(float progress, float ground) {
        const int strides = 7;
        float steps = strides * Mathf.Clamp(Mathf.Min((progress - .043f) / .374f, (.957f - progress) / .37f), 0, 1);
        int planted = Math.Min((int)steps, strides - 1);
        Vector2 Foot(int step) => step <= 0 ? new(ground, LoadingStand.Y) : Treads[step - 1];
        var support = Foot(planted);
        var swing = Step(Foot(planted - 1), Foot(planted + 1), steps - planted);
        var (left, right) = planted % 2 == 0 ? (swing, support) : (support, swing);
        // Transfer the weight onto each tread as the trailing boot leaves the one below.
        float height = ground, back = LoadingStand.Y;
        for (int i = 1; i < strides; i++) {
            var delta = Foot(i) - Foot(i - 1);
            float end = Mathf.Min(strides, i + 1.15f);
            height += delta.X * Mathf.SmoothStep(i - .23f, end, steps);
            back += delta.Y * Mathf.SmoothStep(i - .53f, end, steps);
        }
        float lift = Mathf.SmoothStep(.04f, .095f, progress) * (1 - Mathf.SmoothStep(.905f, .96f, progress));
        float weight = Mathf.Sin(steps * Mathf.Pi / strides);
        float reach = Mathf.SmoothStep(.392f, .517f, progress) * (1 - Mathf.SmoothStep(.598f, .667f, progress));
        float tip = Mathf.SmoothStep(.489f, PourAt, progress) * (1 - Mathf.SmoothStep(.59f, .654f, progress));
        back -= .049f * reach;
        var root = new Transform3D(Basis.Identity, new Vector3(0, height, -back));
        var body = new Pose(Lean: 6 + 9 * weight + 27 * reach + 26 * (1 - lift), Head: 8 + 5 * weight + 14 * tip,
            Sway: 3.5f * Mathf.Sin(steps * Mathf.Pi), Hips: .778f - .018f * weight - .077f * reach - .19f * (1 - lift));
        body = ActorAnimation.OnUnevenGround(body, new(back - left.Y, left.X - height), new(back - right.Y, right.X - height));
        var rest = new Vector3(0, Treads[1].X + .017f, -1.884f);
        var carry = root.Origin + new Vector3(0, 1.01f - .035f * weight, .41f + .045f * weight);
        var pan = new Transform3D(new Basis(Vector3.Right, -.05f * lift * (1 - reach)), rest.Lerp(carry, lift).Lerp(Tipped.Origin, reach));
        pan = pan.InterpolateWith(Tipped, tip);
        return (root, Hold(body, root, pan), pan);
    }

    private static Vector2 Step(Vector2 from, Vector2 to, float phase) {
        float lift = Mathf.SmoothStep(0, .625f, phase);
        float across = Mathf.SmoothStep(.41f, 1, phase);
        float clear = .067f * (lift - Mathf.SmoothStep(.72f, 1, phase));
        return new(Mathf.Lerp(from.X, to.X, lift) + clear, Mathf.Lerp(from.Y, to.Y, across));
    }

    private static Pose Hold(Pose pose, Transform3D root, Transform3D pan) {
        var local = root.AffineInverse() * pan;
        return Hands(pose, local * LeftGrip, local * RightGrip);
    }

    private static Pose Hands(Pose pose, Vector3 left, Vector3 right) {
        (pose, float rollL) = ArmReach.WithHandAt(pose, true, ArmReach.ToTrunk(pose, left), new(.94f, -.55f, -.52f));
        (pose, float rollR) = ArmReach.WithHandAt(pose, false, ArmReach.ToTrunk(pose, right), new(-.94f, -.55f, -.52f));
        return pose with { ArmRollL = rollL, ArmRollR = rollR };
    }

    /// <summary>Each piece slides down the pan to its open edge and tumbles freely from there.</summary>
    internal static Transform3D Coal(int piece, Transform3D pan, float sincePour) {
        bool front = piece < 2;
        int side = piece % 2 == 0 ? BodySide.Left : BodySide.Right;
        float age = sincePour - piece * .048f;
        float roll = side * (front ? .18f : -.31f);
        var lip = new Vector3(side * .073f, .047f, .17f);
        if (age < 0) {
            float slide = Mathf.Clamp(1 + age / (front ? .17f : .29f), 0, 1);
            var at = lip with { Z = Mathf.Lerp(front ? .073f : -.072f, lip.Z, slide * slide) };
            return pan * new Transform3D(new Basis(Vector3.Up, roll), at);
        }
        var velocity = new Vector3(side * (front ? .33f : .15f), front ? -1.04f : -1.37f, front ? .54f : .32f);
        var position = Tipped * lip + age * velocity + Vector3.Down * (.5f * Movement.Gravity * age * age);
        var spin = new Basis(new Vector3(1, side * .4f, -.3f).Normalized(), age * (front ? 11 : 15));
        return new(Tipped.Basis * new Basis(Vector3.Up, roll) * spin, position);
    }

    /// <summary>Start on the same boots with the same grips as the pour, catch the rim, then tip past the hands.</summary>
    internal static (Transform3D Root, Pose Body, Transform3D Pan) Fall(float time) {
        float buckle = Mathf.SmoothStep(0, Impact, time);
        float roll = Mathf.SmoothStep(.15f, .68f, time);
        float drop = Math.Max(0, time - .47f);
        var hips = Pour.Root.Origin + Vector3.Up * Pour.Body.HipHeight;
        hips.Z = Mathf.Lerp(hips.Z, -.49f, buckle) + .48f * Mathf.SmoothStep(.31f, .76f, time);
        hips.Y -= .235f * buckle + .5f * Movement.Gravity * drop * drop;
        var turn = new Basis(Vector3.Right, 2.98f * roll);
        var root = new Transform3D(turn, hips - turn * Vector3.Up * Pour.Body.HipHeight);

        var brace = new Pose(Hips: Pour.Body.Hips, Lean: 42, Twist: -8, Head: -12, SwingL: -5, SwingR: -19,
            KneeL: 62, KneeR: 43, FootL: 2, FootR: 12, SplayL: 5, SplayR: 10);
        var tuck = new Pose(Hips: Pour.Body.Hips, Lean: 10, Twist: 5, Head: 16, SwingL: 18, SwingR: 7, KneeL: 30, KneeR: 22, FootL: 3, FootR: 7);
        // Bend over the planted toes before the trailing boot kicks up.
        var crouch = ActorAnimation.OnUnevenGround(Pour.Body with { Hips = Mathf.Max(.43f, hips.Y - Apron.X) },
            new(-hips.Z - Apron.Y, 0), new(-hips.Z - Apron.Y - .055f, 0));
        float tilt = Mathf.RadToDeg(2.98f * roll);
        crouch = crouch with { SwingL = crouch.SwingL + tilt, SwingR = crouch.SwingR + tilt };
        var body = Pose.Lerp(Pour.Body, brace, buckle);
        body = body.WithLegs(
            Kick(crouch.Leg(true), brace.Leg(true), Mathf.SmoothStep(.21f, .37f, time)),
            Kick(crouch.Leg(false), brace.Leg(false), Mathf.SmoothStep(.175f, .34f, time)));
        body = Pose.Lerp(body, tuck, Mathf.SmoothStep(.32f, .74f, time));
        body = body with { Hips = Pour.Body.Hips };
        var toBody = root.AffineInverse();
        var left = Brace(BodySide.Left, LeftGrip);
        var right = Brace(BodySide.Right, RightGrip);
        return (root, Hands(body, left, right), DroppedPan(time));

        Vector3 Brace(int side, Vector3 grip) {
            // The free hand catches first. The hand on the side of the dropped pan loses its hold first.
            bool free = side == BodySide.Left;
            float reach = Mathf.SmoothStep(Release, free ? Impact - .035f : Impact, time);
            float slip = Mathf.SmoothStep(free ? .45f : .405f, .68f, time);
            var rim = new Vector3(side * .3f, HatchHeight + .04f, -.397f);
            var hand = (Tipped * grip).Lerp(rim, reach);
            hand.X += side * .13f * Mathf.Sin(reach * Mathf.Pi);
            var tucked = ArmReach.FromTrunk(body, new(side * .20f, .66f, .15f));
            return (toBody * hand).Lerp(tucked, slip);
        }
    }

    private static ActorAnimation.LegAngles Kick(ActorAnimation.LegAngles bent, ActorAnimation.LegAngles extended, float weight) {
        var leg = bent + (extended - bent) * weight;
        return leg with { Knee = leg.Knee + 30 * Mathf.Sin(Mathf.Pi * weight) };
    }

    private static Transform3D DroppedPan(float time) {
        if (time <= Release) return Tipped;
        const float ground = .017f, speed = .34f;
        float flight = (speed + MathF.Sqrt(speed * speed + 2 * Movement.Gravity * (Tipped.Origin.Y - ground))) / Movement.Gravity;
        float age = Math.Min(time - Release, flight);
        var at = Tipped.Origin + new Vector3(-2.57f, speed, 2.16f) * age;
        at.Y -= .5f * Movement.Gravity * age * age;
        float spin = age / flight;
        var tilt = new Basis(Vector3.Right, Mathf.Lerp(TipAngle, 0, spin));
        float bounce = Mathf.Clamp((time - Release - flight) / .22f, 0, 1);
        at.Y += .11f * bounce * (1 - bounce);
        at.X -= .15f * bounce;
        return new(new Basis(Vector3.Up, spin * 1.25f) * tilt, at);
    }
}
