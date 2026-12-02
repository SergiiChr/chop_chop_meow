using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Poses a wolf jumping a ledge: a crouch, then a leap clear over the lip with the paws folded under the body, landing on
/// the forepaws first; up a tall ledge one kick of the hind paws off the wall on the way.
/// Paws that touch the ledge, the wall or the ground stay where they touch while the body passes over them.
/// </summary>
internal static class WolfJumpPoses {
    /// <summary>How tipped the body is while its hind paws push off a wall, in degrees, nose up.</summary>
    private const float Upright = -70;
    /// <summary>How far ahead of the ground point under the body the nose is with the body level, and how high the head is.</summary>
    private const float Nose = .80f, HeadUp = .70f;
    /// <summary>How far above the top the head rises while the body eases off tipping up to keep it out of the wall.</summary>
    private const float HeadClear = .20f;

    internal static void Show(WolfModel model, WolfJump jump, float t, float dt) {
        Span<Vector3> paws = stackalloc Vector3[4];
        var body = Body(jump, t, paws);
        var k = jump.Timing;
        float air = Window(t, k.Takeoff, k.Takeoff + .06f, k.Contact - .04f, k.Contact);
        float wall = (jump.Edge - jump.At(t)).Dot(jump.Forward);
        float from = jump.FromHeight - jump.HeightAt(t), to = jump.ToHeight - jump.HeightAt(t);
        for (int leg = 0; leg < 4; leg++) {
            bool hind = leg >= 2;
            // A paw on the face presses flat against it; in the air a foreleg folds and a hind leg tucks.
            bool onWall = Math.Abs(paws[leg].Z - wall) < .08f && paws[leg].Y > Math.Min(from, to) + .1f && paws[leg].Y < Math.Max(from, to);
            float lower = onWall ? (hind ? 40 : -20) : hind ? 2 - 40 * air : 10 - 50 * air;
            float paw = onWall ? (hind ? 75 : 40) : -20 * air;
            body = body.WithLeg(leg, WolfModel.ReachTo(body, leg, paws[leg], lower, paw));
        }
        model.Pose(WolfMotion.Jump, body, dt);
    }

    /// <summary>
    /// The body's pose at <paramref name="t"/>, a share of the jump, with its legs still to be solved, and where each paw is
    /// under it, in the model.
    /// </summary>
    internal static WolfPose Body(WolfJump jump, float t, Span<Vector3> paws) {
        var k = jump.Timing;
        // The body tips from where the paws stand and how it flies; paws folded in the air then hang from the tipped body.
        Paws(jump, t, paws, null);
        float air = Window(t, k.Takeoff, k.Takeoff + .06f, k.Contact - .04f, k.Contact);
        // In the air the body lies along its flight, half as steep; on the ground it lies along its paws.
        float pitch = jump.Kind == WolfJumpKind.FallsShort ? Standing(paws) : Mathf.Lerp(Standing(paws), Flying(jump, t), air);
        float kick = k.KickTo > 0 ? Window(t, k.KickFrom - .06f, k.KickFrom, k.KickTo, k.KickTo + .06f) : 0;
        if (jump.Kind == WolfJumpKind.WallUp) pitch = Mathf.Lerp(pitch, Upright, kick);
        // Below the top, close to the face, the body tips up enough to keep its head out of the wall, easing off as the head
        // rises past the top.
        float room = (jump.Edge - jump.At(t)).Dot(jump.Forward);
        float below = Math.Clamp((jump.ToHeight + HeadClear - jump.HeightAt(t) - HeadUp) / HeadClear, 0, 1);
        if (room > 0 && below > 0)
            pitch = Mathf.Lerp(pitch, Math.Min(pitch, -Mathf.RadToDeg(MathF.Acos(Math.Clamp(room / Nose, 0, 1)))), below);
        float crouch = Window(t, 0, k.Takeoff * .7f, k.Takeoff * .7f, k.Takeoff + .04f);
        float absorb = Window(t, k.Contact, k.Landed, k.Landed, 1);
        var body = new WolfPose(Lift: -.10f * crouch - .08f * absorb, Pitch: pitch, Flex: 10 * crouch - 12 * air + 14 * kick,
            Neck: 10 + 12 * crouch - 6 * air, Head: -8 - 6 * crouch + 10 * air, Jaw: 6 + 8 * air, Ears: 10 + 18 * air,
            Snarl: .5f, Tail: -60 + 30 * air, Curl: -6);
        Paws(jump, t, paws, body);
        return body;
    }

    /// <summary>
    /// Where each paw is at <paramref name="t"/>, a share of the jump, in the model: across, up from the ground point under
    /// the body, and ahead along the jump.
    /// A paw folded in the air hangs from its leg under <paramref name="body"/>, or under a level body without one.
    /// </summary>
    private static void Paws(WolfJump jump, float t, Span<Vector3> paws, WolfPose? body) {
        var k = jump.Timing;
        var at = jump.At(t);
        float ground = jump.HeightAt(t);
        var forward = jump.Forward;
        float Ahead(Vector2 p) => (p - at).Dot(forward);
        float wall = Ahead(jump.Edge), from = jump.FromHeight - ground, to = jump.ToHeight - ground;
        for (int leg = 0; leg < 4; leg++) {
            bool hind = leg >= 2;
            float x = WolfShape.Pivot(leg).X;
            var folded = Folded(leg, body, jump.Kind == WolfJumpKind.Down);
            float home = WolfModel.Home(leg);
            var takeoff = new Vector3(x, from + WolfShape.Sole, Ahead(jump.From + forward * home));
            var landed = new Vector3(x, to + WolfShape.Sole, Ahead(jump.Landing + forward * home));
            paws[leg] = jump.Kind switch {
                WolfJumpKind.WallUp => WallUp(k, t, hind, x, wall, from, to, takeoff, landed, folded),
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
        var inAir = folded.Lerp(takeoff, 1 - Mathf.SmoothStep(leaves, leaves + .2f * span, t));
        return inAir.Lerp(landed, Mathf.SmoothStep(lands - .3f * span, lands, t));
    }

    /// <summary>
    /// Up a tall ledge: a spring at the face, the hind paws push off it once while the forepaws reach past the lip, then
    /// a leap clear over the top.
    /// </summary>
    private static Vector3 WallUp(WolfJump.Keys k, float t, bool hind, float x, float wall, float from, float to,
        Vector3 takeoff, Vector3 landed, Vector3 folded) {
        // The hind paws push off a little below where the body meets the wall, and the forepaws reach just past the lip
        // without taking hold.
        var onFace = hind ? new Vector3(x, Mathf.Lerp(from, to, WolfJump.KickAt) - .05f, wall - .03f)
            : new Vector3(x, to + .12f, wall - .06f);
        float leaves = k.Takeoff + (hind ? .03f : 0);
        if (t < leaves) return takeoff;
        if (t < k.KickFrom) return takeoff.Lerp(onFace, Mathf.SmoothStep(leaves, k.KickFrom, t));
        if (t < k.KickTo) return onFace;
        float lands = hind ? k.Landed : k.Contact, span = lands - k.KickTo;
        if (t >= lands) return landed;
        // The forepaws swing from past the lip over the top to where they land, never below it.
        if (!hind) return Arc(onFace, new Vector3(x, to + .30f, wall + .20f), landed, Mathf.SmoothStep(k.KickTo, lands, t));
        var inAir = folded.Lerp(onFace, 1 - Mathf.SmoothStep(k.KickTo, k.KickTo + .25f * span, t));
        return inAir.Lerp(landed, Mathf.SmoothStep(lands - .35f * span, lands, t));
    }

    /// <summary>A point on a smooth curve from <paramref name="a"/> through near <paramref name="mid"/> to <paramref name="b"/>.</summary>
    private static Vector3 Arc(Vector3 a, Vector3 mid, Vector3 b, float u) => a.Lerp(mid, u).Lerp(mid.Lerp(b, u), u);

    /// <summary>
    /// Where a paw is with its leg folded under <paramref name="body"/> in the air: a little ahead of straight below the top
    /// of its leg, measured along the tipped body, or below a level body without one.
    /// Leaping down, the hind paws tuck further forward under the belly, so they pass over the lip while the body is still high.
    /// </summary>
    private static Vector3 Folded(int leg, WolfPose? body, bool down) {
        var fold = new Vector3(0, -.27f, leg < 2 ? .06f : down ? .20f : .04f);
        return body is WolfPose tipped ? WolfModel.FromLegTop(tipped, leg, fold) : WolfShape.Pivot(leg) + fold;
    }

    /// <summary>A kick off a wall too tall for it: the forepaws scrape at the face and slide down, and it hops back.</summary>
    private static Vector3 FallsShort(WolfJump.Keys k, float t, bool hind, float x, float wall, float from, Vector3 takeoff,
        WolfJump jump) {
        float reach = Math.Min(jump.ToHeight - jump.FromHeight, SurfaceCrossing.TallestClimb) - .35f;
        var high = new Vector3(x, from + reach + (hind ? -.75f : .35f), wall - .03f);
        var low = new Vector3(x, from + WolfShape.Sole, wall - (hind ? .75f : .12f));
        if (t < k.Takeoff + (hind ? .05f : 0)) return takeoff;
        if (t < k.KickTo) return takeoff.Lerp(high, Mathf.SmoothStep(k.Takeoff, k.KickFrom, t));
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
