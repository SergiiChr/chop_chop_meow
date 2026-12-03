using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Poses a wolf jumping a ledge: a crouch, then a leap clear over the lip with the paws folded under the body, landing on
/// the forepaws first; up a tall ledge the forelegs and hind legs push off the wall in turn.
/// Paws that touch the ledge, the wall or the ground stay where they touch while the body passes over them.
/// </summary>
internal static class WolfJumpPoses {
    /// <summary>How tipped the body is while its hind paws push off a wall, in degrees, nose up.</summary>
    private const float Upright = -84;
    /// <summary>How far ahead of the ground point under the body the nose is with the body level, and how high the head is.</summary>
    private const float Nose = .80f, HeadUp = .70f;
    /// <summary>How far above the top the head rises while the body eases off tipping up to keep it out of the wall.</summary>
    private const float HeadClear = .20f;

    internal static void Show(WolfModel model, WolfJump jump, float t, float dt) {
        Span<Vector3> paws = stackalloc Vector3[4];
        var body = Body(jump, t, paws);
        var k = jump.Timing;
        float scrape = jump.Kind == WolfJumpKind.FallsShort ? Window(t, k.Takeoff, k.KickFrom, k.KickTo, k.KickTo + .12f) : 0;
        for (int leg = 0; leg < 4; leg++) {
            bool hind = leg >= 2;
            float leaves = k.Takeoff + (hind ? .05f : 0), lands = hind ? k.Landed : k.Contact;
            float air = Window(t, leaves, leaves + .14f, lands - .14f, lands);
            float paw = Mathf.Lerp(-22 * air, hind ? 75 : 40, scrape);
            if (jump.Kind == WolfJumpKind.WallUp) {
                var (plant, lift) = WallContact(k, leg);
                float press = Window(t, k.Takeoff, plant - .025f, lift, lift + .10f);
                paw = Mathf.Lerp(-22 * air, 75, press);
            }
            body = body.WithLeg(leg, WolfModel.JumpLeg(body, leg, paws[leg], paw));
        }
        model.Pose(WolfMotion.Jump, body, dt);
    }

    /// <summary>
    /// The body's pose at <paramref name="t"/>, a share of the jump, with its legs still to be solved, and where each paw is
    /// under it, in the model.
    /// </summary>
    private static WolfPose Body(WolfJump jump, float t, Span<Vector3> paws) {
        var k = jump.Timing;
        float fly = WolfJump.Ramp(t, k.KickTo > 0 ? k.KickTo : k.Takeoff, k.Contact);
        // The body tips from where the paws stand and how it flies; paws folded in the air then hang from the tipped body.
        Paws(jump, t, fly, paws, null);
        float air = Window(t, k.Takeoff, k.Takeoff + .06f, k.Contact - .04f, k.Contact);
        // In the air the body lies along its flight, half as steep; on the ground it lies along its paws.
        float pitch = jump.Kind == WolfJumpKind.FallsShort ? Standing(paws) : Mathf.Lerp(Standing(paws), Flying(jump, t), air);
        float kick = k.KickTo > 0 ? Window(t, k.KickFrom - .06f, k.KickFrom, k.KickTo, k.KickTo + .06f) : 0;
        float rear = jump.Kind == WolfJumpKind.WallUp
            ? Window(t, k.Takeoff, k.ForePlant, k.KickTo + .02f, k.KickTo + .18f) : 0;
        pitch = Mathf.Lerp(pitch, Upright, rear);
        // Below the top, close to the face, the body tips up enough to keep its head out of the wall, easing off as the head
        // rises past the top.
        float room = (jump.Edge - jump.At(t)).Dot(jump.Forward);
        float below = Math.Clamp((jump.ToHeight + HeadClear - jump.HeightAt(t) - HeadUp) / HeadClear, 0, 1);
        if (room > 0 && below > 0)
            pitch = Mathf.Lerp(pitch, Math.Min(pitch, -Mathf.RadToDeg(MathF.Acos(Math.Clamp(room / Nose, 0, 1)))), below);
        float crouch = Window(t, 0, k.Takeoff * .7f, k.Takeoff * .7f, k.Takeoff + .04f);
        float absorb = Window(t, k.Contact, k.Landed, k.Landed, 1);
        float gather = MathF.Sin(Mathf.Pi * fly) * air;
        float load = jump.Kind == WolfJumpKind.WallUp
            ? Window(t, k.KickFrom - .07f, k.KickFrom, Mathf.Lerp(k.KickFrom, k.KickTo, .18f), k.KickTo) : 0;
        float catchWall = jump.Kind == WolfJumpKind.WallUp
            ? Window(t, k.Takeoff, k.ForePlant, Mathf.Lerp(k.ForePlant, k.KickFrom, .40f), k.KickFrom) : 0;
        var body = new WolfPose(Lift: -.13f * crouch - .11f * absorb - .07f * load - .07f * catchWall,
            Surge: -.060f * load + .15f * catchWall - .065f * rear, Pitch: pitch,
            Flex: 18 * crouch - 19 * air + 36 * gather + 14 * kick + 22 * load + 12 * absorb,
            Neck: 10 + 12 * crouch - .45f * pitch - 14 * gather - 36 * rear, Head: -8 - 6 * crouch - .15f * pitch - 10 * rear,
            Jaw: 6 + 8 * air, Ears: 10 + 18 * air, Snarl: .5f,
            Tail: -60 - 12 * crouch + 22 * air + 24 * gather + 20 * absorb - 20 * load, Curl: -6 + 15 * gather);
        Paws(jump, t, fly, paws, body);
        return body;
    }

    /// <summary>
    /// Where each paw is at <paramref name="t"/>, a share of the jump, in the model: across, up from the ground point under
    /// the body, and ahead along the jump.
    /// A paw folded in the air hangs from its leg under <paramref name="body"/>, or under a level body without one.
    /// </summary>
    private static void Paws(WolfJump jump, float t, float fly, Span<Vector3> paws, WolfPose? body) {
        var k = jump.Timing;
        var at = jump.At(t);
        float ground = jump.HeightAt(t);
        var forward = jump.Forward;
        var lastStep = jump.Kind == WolfJumpKind.WallUp ? jump.At(k.Takeoff * .5f) : jump.From;
        float Ahead(Vector2 p) => (p - at).Dot(forward);
        float wall = Ahead(jump.Edge), from = jump.FromHeight - ground, to = jump.ToHeight - ground;
        for (int leg = 0; leg < 4; leg++) {
            bool hind = leg >= 2;
            float x = WolfShape.Pivot(leg).X;
            var folded = Folded(leg, body, fly, jump.Kind);
            float home = WolfModel.Home(leg);
            var takeoff = new Vector3(x, from + WolfShape.Sole, Ahead(lastStep + forward * home));
            var landed = new Vector3(x, to + WolfShape.Sole, Ahead(jump.Landing + forward * home));
            paws[leg] = jump.Kind switch {
                WolfJumpKind.WallUp => WallUp(k, t, leg, x, wall + (x > 0 ? jump.RightPawDepth : jump.LeftPawDepth), from, to, takeoff, landed, folded),
                WolfJumpKind.FallsShort => FallsShort(k, t, hind, x, wall, from, takeoff, jump),
                _ => Leap(k, t, hind, takeoff, landed, folded)
            };
        }
    }

    /// <summary>
    /// A leap clear over a ledge, up or down: the paws fold under the body in the air and reach for the far side,
    /// forepaws landing first.
    /// </summary>
    private static Vector3 Leap(WolfJump.Keys k, float t, bool hind, Vector3 takeoff, Vector3 landed, Vector3 folded) {
        float leaves = k.Takeoff + (hind ? .03f : 0), lands = hind ? k.Landed : k.Contact;
        if (t < leaves) return takeoff;
        if (t >= lands) return landed;
        float span = lands - leaves;
        var inAir = folded.Lerp(takeoff, 1 - Mathf.SmoothStep(leaves, leaves + (hind ? .22f : .15f) * span, t));
        return inAir.Lerp(landed, Mathf.SmoothStep(lands - .3f * span, lands, t));
    }

    /// <summary>When each paw takes the wolf's weight and finishes its stroke on the wall.</summary>
    private static (float Plant, float Lift) WallContact(WolfJump.Keys k, int leg) {
        float stride = .038f / k.Seconds;
        return leg switch {
            0 => (k.ForePlant, k.KickFrom - 2 * stride),
            1 => (k.ForePlant + 2.4f * stride, k.KickFrom + 1.4f * stride),
            2 => (k.KickFrom - stride, k.KickTo),
            _ => (k.KickFrom - 2 * stride, k.KickTo - stride)
        };
    }

    /// <summary>The forepaws catch high on the face. The hind paws gather underneath and drive the wolf over the lip.</summary>
    private static Vector3 WallUp(WolfJump.Keys k, float t, int leg, float x, float wall, float from, float to,
        Vector3 takeoff, Vector3 landed, Vector3 folded) {
        bool hind = leg >= 2;
        // The paw that releases first stands lower and straightens first.
        float foothold = Mathf.Lerp(from, to, WolfJump.KickAt);
        float grip = foothold + (leg switch { 0 => .54f, 1 => .69f, 2 => .105f, _ => .015f });
        var onFace = new Vector3(x, Math.Min(grip, to - .10f), wall - .051f);
        float leaves = k.Takeoff + (hind ? .03f : 0);
        var (grips, releases) = WallContact(k, leg);
        if (t < grips) {
            if (!hind) return takeoff.Lerp(onFace, Mathf.SmoothStep(leaves, grips, t));
            float swing = Mathf.Lerp(leaves, grips, .38f);
            var trailing = takeoff.Lerp(folded, Mathf.SmoothStep(leaves, swing, t));
            trailing.Y = Math.Max(trailing.Y, from + WolfShape.Sole + .04f * Mathf.SmoothStep(leaves, swing, t));
            return trailing.Lerp(onFace, Mathf.SmoothStep(swing, grips, t));
        }
        if (t < releases) return onFace;
        float lands = hind ? k.Landed : k.Contact, span = lands - releases;
        if (t >= lands) return landed;
        // Peel the wrist away from the face and carry it up past the opposite paw on the recovery stroke.
        if (!hind) folded += new Vector3(0, .33f, -.11f) * (1 - Mathf.SmoothStep(k.KickTo, lands, t));
        float recover = hind ? .22f * span : .14f / k.Seconds;
        var inAir = onFace.Lerp(folded, Mathf.SmoothStep(releases, releases + recover, t));
        // Keep the turning toes outside the face until the whole paw has risen past the lip.
        float clear = Mathf.Lerp(.051f, .14f, Mathf.SmoothStep(releases, releases + .06f, t));
        inAir.Z = Mathf.Lerp(Math.Min(inAir.Z, wall - clear), inAir.Z, Mathf.SmoothStep(to + .08f, to + .24f, inAir.Y));
        return inAir.Lerp(landed, Mathf.SmoothStep(lands - .35f * span, lands, t));
    }

    /// <summary>
    /// Where a paw is with its leg folded under <paramref name="body"/> in the air: a little ahead of straight below the top
    /// of its leg, measured along the tipped body, or below a level body without one.
    /// Leaping down, the hind paws tuck further forward under the belly, so they pass over the lip while the body is still high.
    /// </summary>
    private static Vector3 Folded(int leg, WolfPose? body, float fly, WolfJumpKind kind) {
        // The hind feet trail the hips at push-off and sweep forward under the belly to clear the lip.
        // The forelegs gather on the rise and open ahead of the chest for landing.
        float lead = leg % 2 == 0 ? .04f : -.04f;
        float swing = Mathf.SmoothStep(.05f, .85f, fly + lead);
        bool down = kind == WolfJumpKind.Down, wall = kind == WolfJumpKind.WallUp;
        float reach = Mathf.SmoothStep(wall ? .10f : .40f, .93f, fly + lead);
        var fold = leg >= 2
            ? new Vector3(0, -.36f + .09f * swing, Mathf.Lerp(down ? .06f : -.30f, down ? .28f : .16f, swing))
            : new Vector3(0, (wall ? -.38f : -.28f) - .13f * reach, (wall ? .04f : -.06f) + .32f * reach);
        var paw = body is WolfPose tipped ? WolfModel.FromLegTop(tipped, leg, fold) : WolfShape.Pivot(leg) + fold;
        // The forelegs hang lower against an upright chest than when the body levels out for landing.
        return wall && leg < 2 ? paw + Vector3.Down * (.18f * (1 - reach)) : paw;
    }

    /// <summary>A kick off a wall too tall for it: the forepaws scrape at the face and slide down, and it hops back.</summary>
    private static Vector3 FallsShort(WolfJump.Keys k, float t, bool hind, float x, float wall, float from, Vector3 takeoff,
        WolfJump jump) {
        float reach = Math.Min(jump.ToHeight - jump.FromHeight, SurfaceCrossing.TallestClimb) - .35f;
        var high = new Vector3(x, from + reach + (hind ? -.75f : .35f), wall - .03f);
        var low = new Vector3(x, from + WolfShape.Sole, wall - (hind ? .75f : .12f));
        float leaves = k.Takeoff + (hind ? .05f : 0);
        if (t < k.KickTo) return takeoff.Lerp(high, Mathf.SmoothStep(leaves, k.KickFrom, t));
        if (t < k.Contact) return high.Lerp(low, Mathf.SmoothStep(k.KickTo, k.Contact, t));
        return low.Lerp(takeoff, Mathf.SmoothStep(.72f, k.Landed, t));
    }

    /// <summary>The body's pitch lying along its paws: nose up while the forepaws are higher, nose down while they are lower.</summary>
    private static float Standing(ReadOnlySpan<Vector3> paws) {
        float front = (paws[0].Y + paws[1].Y) / 2, back = (paws[2].Y + paws[3].Y) / 2;
        float apart = Math.Max(.15f, Math.Min(.67f, (paws[0].Z + paws[1].Z - paws[2].Z - paws[3].Z) / 2));
        return Math.Clamp(-Mathf.RadToDeg(MathF.Atan2(front - back, apart)), -80, 45);
    }

    /// <summary>The body's pitch lying half as steep as its flight at <paramref name="t"/>.</summary>
    private static float Flying(WolfJump jump, float t) {
        float before = Math.Max(0, t - .01f), after = Math.Min(1, t + .01f);
        float rise = jump.HeightAt(after) - jump.HeightAt(before);
        float run = (jump.At(after) - jump.At(before)).Dot(jump.Forward);
        return Math.Clamp(-.5f * Mathf.RadToDeg(MathF.Atan2(rise, Math.Max(run, .001f))), -45, 40);
    }

    private static float Window(float t, float start, float hold, float release, float end) =>
        Mathf.SmoothStep(start, hold, t) * (1 - Mathf.SmoothStep(release, end, t));
}
