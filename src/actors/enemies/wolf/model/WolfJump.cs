using System;
using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

/// <summary>Ground movement before a wolf that met a wall at close quarters springs at it.</summary>
public enum WolfRunUp { None, BackingUp, Running }

/// <summary>
/// A wolf's jump over a ledge, saved and sent with the wolf: where it took off, the ledge's face, where it aims to land,
/// the heights of both sides and how far into the jump it is.
/// The wolf's place and height follow from these, so every machine draws the same jump.
/// </summary>
public sealed class WolfJump {
    public WolfJumpKind Kind { get; set; }
    public WolfRunUp RunUp { get; set; }
    public float FromX { get; set; }
    public float FromY { get; set; }
    public float EdgeX { get; set; }
    public float EdgeY { get; set; }
    public float ToX { get; set; }
    public float ToY { get; set; }
    public float FromHeight { get; set; }
    public float ToHeight { get; set; }
    /// <summary>Distance along the approach from the centre of the face to each side's footholds.</summary>
    public float RightPawDepth { get; set; }
    public float LeftPawDepth { get; set; }
    /// <summary>Seconds since the wolf crouched to jump.</summary>
    public float Time { get; set; }

    [JsonIgnore] public Vector2 From { get => new(FromX, FromY); init { FromX = value.X; FromY = value.Y; } }
    [JsonIgnore] public Vector2 Edge { get => new(EdgeX, EdgeY); init { EdgeX = value.X; EdgeY = value.Y; } }
    [JsonIgnore] public Vector2 To { get => new(ToX, ToY); init { ToX = value.X; ToY = value.Y; } }

    /// <summary>
    /// The share of the jump at which the paws leave the ground, the hind paws meet and leave the wall, the forepaws
    /// reach the far side and all four stand there.
    /// </summary>
    internal readonly record struct Keys(float Seconds, float Takeoff, float KickFrom, float KickTo, float Contact, float Landed) {
        /// <summary>When the first forepaw catches the face on a wall jump.</summary>
        internal float ForePlant => KickFrom - ForePush / Seconds;
    }

    /// <summary>How fast a wolf in the air falls, in metres per second each second.</summary>
    private const float Gravity = 9.8f;
    /// <summary>
    /// How high over the top the ground point under the body rises jumping up, so all four paws pass clear of the lip,
    /// and how high it hops leaping down.
    /// </summary>
    private const float Clear = .30f, Hop = .25f;
    /// <summary>Seconds crouched before the spring, between the forepaws and the hind paws landing, and settling after.</summary>
    private const float Crouch = .16f, HindsAfter = .07f, Settling = .20f;
    /// <summary>
    /// The height where the hind legs start their push, as a share of the face.
    /// </summary>
    internal const float KickAt = .47f;
    /// <summary>Seconds on the forepaws and the rise from the foreleg and hind-leg strokes, in metres.</summary>
    private const float ForePush = .27f, ForeLift = .41f, ReleaseLift = .29f;

    internal Keys Timing {
        get {
            switch (Kind) {
                case WolfJumpKind.Up:
                case WolfJumpKind.Down: {
                        float air = Flight(FromHeight, ToHeight, Peak), seconds = Crouch + air + HindsAfter + Settling;
                        return new(seconds, Crouch / seconds, 0, 0, (Crouch + air) / seconds, (Crouch + air + HindsAfter) / seconds);
                    }
                case WolfJumpKind.WallUp: {
                        float catchHeight = KickHeight - ForeLift, release = KickHeight + ReleaseLift;
                        float hindPlant = Crouch + Flight(FromHeight, catchHeight, CatchPeak) + ForePush;
                        float launch = MathF.Sqrt(2 * Gravity * (Peak - release));
                        float kicked = hindPlant + 2 * ReleaseLift / launch;
                        float landed = kicked + Flight(release, ToHeight, Peak);
                        float seconds = landed + HindsAfter + Settling;
                        return new(seconds, Crouch / seconds, hindPlant / seconds, kicked / seconds, landed / seconds,
                            (landed + HindsAfter) / seconds);
                    }
                default:
                    return new(1.2f, .14f, .30f, .43f, .66f, .92f);
            }
        }
    }

    /// <summary>How far from the face the incoming and outgoing flights would meet, in metres.</summary>
    private const float WallGap = .43f;
    /// <summary>The longest jump saved or sent, from take-off to landing, in metres.</summary>
    private const float Longest = 3;

    internal float Progress => Math.Clamp(Time / Timing.Seconds, 0, 1);
    internal bool Done => Time >= Timing.Seconds;
    internal Vector2 Forward => (Edge - From).Normalized();

    internal bool Valid => Enum.IsDefined(Kind) && Enum.IsDefined(RunUp) &&
        (RunUp == WolfRunUp.None || (Kind == WolfJumpKind.WallUp && Time == 0)) && From.IsFinite() && Edge.IsFinite() && To.IsFinite() &&
        Math.Abs(RightPawDepth) <= .76f && Math.Abs(LeftPawDepth) <= .76f && float.IsFinite(FromHeight) && float.IsFinite(ToHeight) &&
        Time >= 0 && Time <= Timing.Seconds &&
        From.DistanceTo(To) is > 0 and <= Longest && From.DistanceTo(Edge) > 0;

    /// <summary>The share of the way from takeoff to landing for a given gap to the face.</summary>
    private float WallShare(float gap) => Math.Clamp((From.DistanceTo(Edge) - gap) / From.DistanceTo(To), 0, .95f);

    /// <summary>The height on the face around which the hind paws brace and push.</summary>
    private float KickHeight => FromHeight + KickAt * (ToHeight - FromHeight);

    // A downhill approach can put takeoff above the first foothold. Allow a short arc down to it.
    private float CatchPeak => Math.Max(FromHeight + .06f, KickHeight - ForeLift);

    /// <summary>The highest the ground point under the body gets on the way over.</summary>
    private float Peak => Math.Max(FromHeight, ToHeight) + (Kind == WolfJumpKind.Down ? Hop : Clear);

    /// <summary>Where the wolf is over the ground at <paramref name="t"/>, a share of the jump.</summary>
    internal Vector2 At(float t) {
        var k = Timing;
        // In the air the wolf keeps its speed over the ground, as anything thrown does.
        float share = Kind switch {
            WolfJumpKind.WallUp => OverWall(k, t),
            WolfJumpKind.FallsShort => WallShare(.20f) * Mathf.SmoothStep(k.Takeoff, k.KickFrom, t) * (1 - Mathf.SmoothStep(.72f, k.Landed, t)),
            _ => Ramp(t, k.Takeoff, k.Contact)
        };
        return From.Lerp(To, share);
    }

    /// <summary>The two flights meet at the wall, with the forward speed changing steadily through the push.</summary>
    private float OverWall(Keys k, float t) {
        float mid = (k.KickFrom + k.KickTo) / 2, wall = WallShare(WallGap);
        float stride = Math.Max(0, From.DistanceTo(Edge) - WolfJumps.Takeoff) / From.DistanceTo(To);
        float approach = (wall - stride) / (mid - k.Takeoff), away = (1 - wall) / (k.Contact - mid);
        if (t <= k.KickFrom) {
            // Carry the last running stride through takeoff. The forepaws absorb that extra forward speed as they plant.
            float brake = .05f / k.Seconds, catching = Math.Clamp(t - k.ForePlant, 0, brake);
            float run = (Math.Min(t, k.ForePlant) + catching * (1 - .5f * catching / brake)) / (k.ForePlant + .5f * brake);
            return stride * run + approach * Math.Max(0, t - k.Takeoff);
        }
        if (t >= k.KickTo) return 1 - away * Math.Max(0, k.Contact - t);
        float pushing = t - k.KickFrom;
        return stride + approach * (t - k.Takeoff) + .5f * (away - approach) * pushing * pushing / (k.KickTo - k.KickFrom);
    }

    /// <summary>How high the ground point under the wolf's body is at <paramref name="t"/>, a share of the jump.</summary>
    internal float HeightAt(float t) {
        var k = Timing;
        switch (Kind) {
            case WolfJumpKind.Up:
            case WolfJumpKind.Down:
                return Thrown(Ramp(t, k.Takeoff, k.Contact), FromHeight, ToHeight, Peak);
            case WolfJumpKind.WallUp:
                return WallHeight(k, t);
            default:
                // It gets its forepaws no higher than a jump of its own reaches, then drops back to the foot of the wall.
                float rise = ToHeight - FromHeight, peak = Math.Min(rise, SurfaceCrossing.TallestClimb) - .80f;
                float up = Mathf.SmoothStep(k.Takeoff, k.KickTo, t), fall = Ramp(t, k.KickTo + .02f, k.Contact);
                return FromHeight + peak * up * (1 - fall * fall) + .08f * MathF.Sin(MathF.PI * Ramp(t, .72f, k.Landed));
        }
    }

    /// <summary>
    /// The forelegs drive the chest up to the hind paws' push. The hind legs straighten under the wolf, accelerating it
    /// from that gather to the launch speed for the flight over the lip.
    /// </summary>
    private float WallHeight(Keys k, float t) {
        float caught = KickHeight - ForeLift;
        if (t < k.ForePlant) return Thrown(Ramp(t, k.Takeoff, k.ForePlant), FromHeight, caught, CatchPeak);
        if (t < k.KickFrom) return Mathf.Lerp(caught, KickHeight, Mathf.SmoothStep(k.ForePlant, k.KickFrom, t));
        float release = KickHeight + ReleaseLift;
        if (t >= k.KickTo) return Thrown(Ramp(t, k.KickTo, k.Contact), release, ToHeight, Peak);
        float u = Ramp(t, k.KickFrom, k.KickTo);
        return KickHeight + ReleaseLift * u * u;
    }

    /// <summary>Seconds in the air going from one height to another over a top at <paramref name="peak"/>.</summary>
    private static float Flight(float from, float to, float peak) =>
        MathF.Sqrt(2 * (peak - from) / Gravity) + MathF.Sqrt(2 * (peak - to) / Gravity);

    /// <summary>
    /// The height at <paramref name="u"/>, a share of the time in the air, of something thrown from one height to another
    /// over a top at <paramref name="peak"/>.
    /// </summary>
    private static float Thrown(float u, float from, float to, float peak) {
        float rise = to - from, top = peak - from;
        float a = 2 * top - rise + 2 * MathF.Sqrt(top * (top - rise));
        return from + (a + rise) * u - a * u * u;
    }

    /// <summary>Where the wolf ends the jump: on the far side, or back where it took off when it falls short.</summary>
    internal Vector2 Landing => Kind == WolfJumpKind.FallsShort ? From : To;

    internal static float Ramp(float t, float from, float to) => Math.Clamp((t - from) / (to - from), 0, 1);
}
