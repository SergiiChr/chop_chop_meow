using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Poses a wolf jumping a ledge: a crouch, the spring, forepaws reaching for the top and the hind legs scrambling after;
/// on a tall ledge one kick of the hind paws off the wall; off a ledge a leap that lands on the forepaws first.
/// Paws that touch the ledge, the wall or the ground stay where they touch while the body passes over them.
/// </summary>
internal static class WolfJumpPoses {
    /// <summary>How far past the lip the forepaws land on its top, and the body length the body's pitch is measured over.</summary>
    private const float OnTop = .14f, Length = .67f;

    internal static void Show(WolfModel model, WolfJump jump, float t, float dt) {
        var k = jump.Timing;
        var at = jump.At(t);
        float ground = jump.HeightAt(t);
        var forward = jump.Forward;
        // Model space: ahead along the jump and up from the ground point under the body.
        float Ahead(Vector2 p) => (p - at).Dot(forward);
        float wall = Ahead(jump.Edge), from = jump.FromHeight - ground, to = jump.ToHeight - ground;
        Span<Vector3> paws = stackalloc Vector3[4];
        for (int leg = 0; leg < 4; leg++) {
            bool hind = leg >= 2;
            float x = WolfShape.Pivot(leg).X;
            float home = WolfModel.Home(leg);
            var takeoff = new Vector3(x, from + WolfShape.Sole, Ahead(jump.From + forward * home));
            var landed = new Vector3(x, to + WolfShape.Sole, Ahead(jump.Landing + forward * home));
            paws[leg] = jump.Kind switch {
                WolfJumpKind.Down => Down(k, t, hind, takeoff, landed),
                WolfJumpKind.FallsShort => FallsShort(k, t, hind, x, wall, from, takeoff, jump),
                _ => Up(k, t, hind, x, wall, from, to, takeoff, landed)
            };
        }
        // The body tips to lie along its paws: nose up while the forepaws are higher, nose down off a ledge, and close
        // to upright with fore and hind paws on the face of a wall.
        float front = (paws[0].Y + paws[1].Y) / 2, back = (paws[2].Y + paws[3].Y) / 2;
        float apart = Math.Max(.15f, Math.Min(Length, (paws[0].Z + paws[1].Z - paws[2].Z - paws[3].Z) / 2));
        float pitch = Math.Clamp(-Mathf.RadToDeg(MathF.Atan2(front - back, apart)), -80, 45);
        float crouch = Window(t, 0, k.Takeoff * .7f, k.Takeoff * .7f, k.Takeoff + .04f);
        float absorb = Window(t, k.Contact, k.Landed - .04f, k.Landed, 1);
        float air = Window(t, k.Takeoff, k.Takeoff + .08f, k.Contact - .06f, k.Contact);
        float kick = k.KickTo > 0 ? Window(t, k.KickFrom - .04f, k.KickFrom, k.KickTo - .04f, k.KickTo) : 0;
        var body = new WolfPose(Lift: -.10f * crouch - .08f * absorb, Pitch: pitch, Flex: 10 * crouch - 12 * air + 14 * kick,
            Neck: 10 + 12 * crouch - 6 * air, Head: -8 - 6 * crouch + 10 * air, Jaw: 6 + 8 * air, Ears: 10 + 18 * air,
            Snarl: .5f, Tail: -60 + 30 * air, Curl: -6);
        for (int leg = 0; leg < 4; leg++) {
            bool hind = leg >= 2;
            // A paw on the face presses flat against it; in the air a foreleg reaches and a hind leg trails.
            bool onWall = Math.Abs(paws[leg].Z - wall) < .06f && paws[leg].Y > Math.Min(from, to) + .1f && paws[leg].Y < Math.Max(from, to);
            float lower = onWall ? (hind ? 40 : -20) : hind ? 2 - 40 * air : 10 - 50 * air;
            float paw = onWall ? (hind ? 75 : 40) : hind ? -20 * air : -20 * air;
            body = body.WithLeg(leg, WolfModel.ReachTo(body, leg, paws[leg], lower, paw));
        }
        model.Pose(WolfMotion.Jump, body, dt);
    }

    /// <summary>Up a ledge, with one kick off the wall on a jump whose keys have one.</summary>
    private static Vector3 Up(WolfJump.Keys k, float t, bool hind, float x, float wall, float from, float to,
        Vector3 takeoff, Vector3 landed) {
        var onTop = new Vector3(x, to + WolfShape.Sole, wall + OnTop + (hind ? -.04f : 0));
        if (!hind) {
            var tucked = new Vector3(x, from + .30f, .32f);
            if (t < k.Takeoff) return takeoff;
            if (k.KickTo > 0) {
                // Up a tall face the forepaws reach high on it during the kick, then over the top.
                var high = new Vector3(x, to - .15f, wall - .03f);
                if (t < k.KickTo) return Arc(takeoff, tucked, high, Mathf.SmoothStep(k.Takeoff, k.KickFrom, t));
                if (t < k.Contact) return Arc(high, high + new Vector3(0, .25f, 0), onTop, Mathf.SmoothStep(k.KickTo, k.Contact, t));
            } else if (t < k.Contact) return Arc(takeoff, tucked, onTop, Mathf.SmoothStep(k.Takeoff, k.Contact, t));
            return onTop.Lerp(landed, Mathf.SmoothStep(k.Landed - .06f, 1, t));
        }
        if (t < k.Takeoff + .05f) return takeoff;
        if (k.KickTo > 0) {
            // One push off the face, about halfway up it.
            var kick = new Vector3(x, from + .45f * (to - from), wall - .03f);
            if (t < k.KickFrom) return takeoff.Lerp(kick, Mathf.SmoothStep(k.Takeoff + .05f, k.KickFrom, t));
            if (t < k.KickTo) return kick;
            return Arc(kick, kick + new Vector3(0, .25f, -.12f), onTop, Mathf.SmoothStep(k.KickTo, k.Landed, t))
                .Lerp(landed, Mathf.SmoothStep(k.Landed, 1, t));
        }
        // The hind paws scrabble up the face once the forepaws hold the top.
        var face = new Vector3(x, Mathf.Lerp(from, to, .55f), wall - .04f);
        if (t < k.Contact) return takeoff.Lerp(face, Mathf.SmoothStep(k.Takeoff + .05f, k.Contact, t));
        return Arc(face, face + new Vector3(0, .2f, -.1f), onTop, Mathf.SmoothStep(k.Contact, k.Landed, t))
            .Lerp(landed, Mathf.SmoothStep(k.Landed, 1, t));
    }

    /// <summary>Off a ledge: forepaws reach down and land first, the hind paws tuck and come down after them.</summary>
    private static Vector3 Down(WolfJump.Keys k, float t, bool hind, Vector3 takeoff, Vector3 landed) {
        float leaves = k.Takeoff + (hind ? .08f : 0), lands = hind ? k.Landed : k.Contact;
        if (t < leaves) return takeoff;
        if (t >= lands) return landed;
        var tucked = new Vector3(takeoff.X, (takeoff.Y + landed.Y) / 2 + .25f, hind ? -.2f : .45f);
        return Arc(takeoff, tucked, landed, Mathf.SmoothStep(leaves, lands, t));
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

    /// <summary>A point on a smooth curve from <paramref name="a"/> through near <paramref name="mid"/> to <paramref name="b"/>.</summary>
    private static Vector3 Arc(Vector3 a, Vector3 mid, Vector3 b, float u) => a.Lerp(mid, u).Lerp(mid.Lerp(b, u), u);

    private static float Window(float t, float start, float hold, float release, float end) =>
        Mathf.SmoothStep(start, hold, t) * (1 - Mathf.SmoothStep(release, end, t));
}
