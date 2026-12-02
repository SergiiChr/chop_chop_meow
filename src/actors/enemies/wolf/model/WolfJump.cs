using System;
using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// A wolf's jump over a ledge, saved and sent with the wolf: where it took off, the ledge's face, where it aims to land,
/// the heights of both sides and how far into the jump it is.
/// The wolf's place and height follow from these, so every machine draws the same jump.
/// </summary>
public sealed class WolfJump {
    public WolfJumpKind Kind { get; set; }
    public float FromX { get; set; }
    public float FromY { get; set; }
    public float EdgeX { get; set; }
    public float EdgeY { get; set; }
    public float ToX { get; set; }
    public float ToY { get; set; }
    public float FromHeight { get; set; }
    public float ToHeight { get; set; }
    /// <summary>Seconds since the wolf crouched to jump.</summary>
    public float Time { get; set; }

    [JsonIgnore] public Vector2 From { get => new(FromX, FromY); init { FromX = value.X; FromY = value.Y; } }
    [JsonIgnore] public Vector2 Edge { get => new(EdgeX, EdgeY); init { EdgeX = value.X; EdgeY = value.Y; } }
    [JsonIgnore] public Vector2 To { get => new(ToX, ToY); init { ToX = value.X; ToY = value.Y; } }

    /// <summary>
    /// The share of the jump at which the paws leave the ground, the hind paws meet and leave the wall, the forepaws
    /// reach the far side and all four stand there.
    /// </summary>
    internal readonly record struct Keys(float Seconds, float Takeoff, float KickFrom, float KickTo, float Contact, float Landed);

    internal Keys Timing => Kind switch {
        WolfJumpKind.Up => new(.62f, .24f, 0, 0, .58f, .82f),
        WolfJumpKind.WallUp => new(.95f, .17f, .36f, .50f, .62f, .84f),
        WolfJumpKind.Down => new(.70f, .16f, 0, 0, .60f, .72f),
        _ => new(1.2f, .14f, .30f, .43f, .66f, .92f)
    };

    /// <summary>How far from the face the wolf's body is while its hind paws push off the wall, in metres.</summary>
    internal const float WallGap = .20f;
    /// <summary>The longest jump saved or sent, from take-off to landing, in metres.</summary>
    private const float Longest = 3;

    internal float Progress => Math.Clamp(Time / Timing.Seconds, 0, 1);
    internal bool Done => Time >= Timing.Seconds;
    internal Vector2 Forward => (Edge - From).Normalized();

    internal bool Valid => Enum.IsDefined(Kind) && From.IsFinite() && Edge.IsFinite() && To.IsFinite() &&
        float.IsFinite(FromHeight) && float.IsFinite(ToHeight) && Time >= 0 && Time <= Timing.Seconds &&
        From.DistanceTo(To) is > 0 and <= Longest && From.DistanceTo(Edge) > 0;

    /// <summary>The share of the way from take-off to landing at which the hind paws meet the wall.</summary>
    private float WallShare => Math.Clamp((From.DistanceTo(Edge) - WallGap) / From.DistanceTo(To), 0, .95f);

    /// <summary>Where the wolf is over the ground at <paramref name="t"/>, a share of the jump.</summary>
    internal Vector2 At(float t) {
        var k = Timing;
        float share = Kind switch {
            WolfJumpKind.WallUp => WallShare * Mathf.SmoothStep(k.Takeoff, k.KickFrom, t) +
                (1 - WallShare) * Mathf.SmoothStep(k.KickTo, k.Landed, t),
            WolfJumpKind.FallsShort => WallShare * Mathf.SmoothStep(k.Takeoff, k.KickFrom, t) * (1 - Mathf.SmoothStep(.72f, k.Landed, t)),
            _ => Mathf.SmoothStep(k.Takeoff - .04f, k.Landed, t)
        };
        return From.Lerp(To, share);
    }

    /// <summary>How high the ground point under the wolf's body is at <paramref name="t"/>, a share of the jump.</summary>
    internal float HeightAt(float t) {
        var k = Timing;
        float rise = ToHeight - FromHeight, air = Ramp(t, k.Takeoff, k.Contact);
        switch (Kind) {
            case WolfJumpKind.Up:
                return FromHeight + rise * (.75f * Mathf.SmoothStep(k.Takeoff, k.Contact, t) + .25f * Mathf.SmoothStep(k.Contact, k.Landed, t))
                    + .10f * MathF.Sin(MathF.PI * air);
            case WolfJumpKind.WallUp:
                return FromHeight + rise * (.55f * Mathf.SmoothStep(k.Takeoff, k.KickFrom, t) + .30f * Mathf.SmoothStep(k.KickFrom, k.KickTo, t)
                    + .15f * Mathf.SmoothStep(k.KickTo, k.Landed, t));
            case WolfJumpKind.Down:
                return FromHeight + rise * air * air + .12f * MathF.Sin(MathF.PI * Math.Min(1, air * 1.6f));
            default:
                // It gets its forepaws no higher than a jump of its own reaches, then drops back to the foot of the wall.
                float peak = Math.Min(rise, SurfaceCrossing.TallestClimb) - .80f;
                float up = Mathf.SmoothStep(k.Takeoff, k.KickTo, t), fall = Ramp(t, k.KickTo + .02f, k.Contact);
                return FromHeight + peak * up * (1 - fall * fall) + .08f * MathF.Sin(MathF.PI * Ramp(t, .72f, k.Landed));
        }
    }

    /// <summary>Where the wolf ends the jump: on the far side, or back where it took off when it falls short.</summary>
    internal Vector2 Landing => Kind == WolfJumpKind.FallsShort ? From : To;

    internal static float Ramp(float t, float from, float to) => Math.Clamp((t - from) / (to - from), 0, 1);
}
