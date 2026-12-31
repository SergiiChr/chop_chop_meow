using System;
using Godot;
using static ChopChopMeow.BeehiveCokeOven;
using static ChopChopMeow.BeehiveCokeOvenProp;

namespace ChopChopMeow;

/// <summary>The loader faces +Z. The origin is at ground level under the middle of the hatch.</summary>
internal static class CokeOvenMotion {
    internal const float Impact = .35f;
    internal const float FirstPieceLands = .42f, PourEnds = .55f;
    private const float Release = .15f, TipAngle = 1.04f;
    internal static readonly Vector3 LeftGrip = new(.19f, 0, -.119f), RightGrip = new(-.19f, 0, -.119f);
    internal static readonly Transform3D Tipped = new(new Basis(Vector3.Right, TipAngle), new Vector3(0, 1.73f, -.055f));

    private static readonly (Transform3D Root, Pose Body, Transform3D Pan) Pour = Load(PourAt, 0);

    /// <summary>One foot bears the weight until the other has landed. On the way down the loader backs down the same treads.</summary>
    internal static (Transform3D Root, Pose Body, Transform3D Pan) Load(float progress, float ground) {
        float steps = Math.Clamp(Math.Min((progress - .055f) / .321f, (.95f - progress) / .316f), 0, 1);
        float lift = Mathf.SmoothStep(.05f, .13f, progress) * (1 - Mathf.SmoothStep(.872f, .96f, progress));
        var start = new Vector2(ground, LoadingStand.Y);
        var left = steps < .50f ? Step(start, FirstTread, steps / .24f)
            : Step(FirstTread, Apron, (steps - .50f) / .27f);
        var right = steps < .78f ? Step(start, SecondTread, (steps - .25f) / .24f)
            : Step(SecondTread, Apron + new Vector2(0, .055f), (steps - .78f) / .22f);
        // Rise onto the lower step before moving forward so the knees clear the high edge of the apron.
        float rise = Mathf.SmoothStep(.155f, .475f, steps) * (FirstTread.X - ground)
            + Mathf.SmoothStep(.41f, .704f, steps) * (SecondTread.X - FirstTread.X)
            + Mathf.SmoothStep(.715f, 1, steps) * (Apron.X - SecondTread.X);
        float stride = Mathf.Lerp(start.Y, FirstTread.Y + .05f, Mathf.SmoothStep(.1f, .47f, steps));
        float weight = Mathf.Sin(steps * Mathf.Pi);
        float reach = Mathf.SmoothStep(.325f, .51f, progress) * (1 - Mathf.SmoothStep(.609f, .713f, progress));
        float tip = Mathf.SmoothStep(.461f, PourAt, progress) * (1 - Mathf.SmoothStep(.612f, .69f, progress));
        float height = ground + rise;
        float back = Mathf.Lerp(stride, Apron.Y + .04f, Mathf.SmoothStep(.47f, .985f, steps)) - .046f * reach;
        var root = new Transform3D(Basis.Identity, new Vector3(0, height, -back));
        var body = new Pose(Lean: 6 + 11 * weight + 27 * reach + 26 * (1 - lift), Head: 8 + 5 * weight + 14 * tip,
            Sway: 3.5f * Mathf.Sin(steps * 4 * Mathf.Pi), Hips: .786f - .03f * weight - .085f * reach - .19f * (1 - lift));
        body = ActorAnimation.OnUnevenGround(body, new(back - left.Y, left.X - height), new(back - right.Y, right.X - height));
        var rest = new Vector3(0, SecondTread.X + .017f, -1.125f);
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
        var at = Tipped.Origin + new Vector3(-2.03f, speed, 1.64f) * age;
        at.Y -= .5f * Movement.Gravity * age * age;
        float spin = age / flight;
        var tilt = new Basis(Vector3.Right, Mathf.Lerp(TipAngle, 0, spin));
        float bounce = Mathf.Clamp((time - Release - flight) / .22f, 0, 1);
        at.Y += .11f * bounce * (1 - bounce);
        at.X -= .15f * bounce;
        return new(new Basis(Vector3.Up, spin * 1.25f) * tilt, at);
    }
}
