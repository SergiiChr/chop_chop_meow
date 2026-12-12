using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Where the body of a player knocked or yanked off their feet backward is as they go over onto their back: how far it has
/// tipped, where the hips are, and where the throat is. The game places the wolves at them by it, and the view draws the
/// fall by it (<see cref="FallBackView"/>).
/// </summary>
public static class Knockdown {
    /// <summary>Seconds a player knocked or yanked off their feet backward takes to land on their back and lie there under the wolf.</summary>
    public const float Seconds = .8f;
    // Shares of the fall: the yank before the hips drop, the seat landing, and the back landing.
    public const float FallDrops = .2f, FallSits = .55f, FallLies = .72f;
    /// <summary>How high the hips stand above the boots in the rig through a fall backward.</summary>
    public const float FallHips = .77f;
    // How high the hips lie once down, and how far the rig tips back by the time the seat lands.
    private const float LyingHips = .17f, SittingTip = 30;
    /// <summary>How far a knocked-down player's feet slide out ahead of where they stood, toward the wolf, as they go over onto their back.</summary>
    public const float KnockDownSlide = .65f;
    /// <summary>The rig's throat: above the feet and a little in front, before a knockdown tips it back.</summary>
    private const float ThroatHeight = 1.31f, ThroatAhead = .06f;

    /// <summary>
    /// How far a body falling backward has tipped back, in degrees, and where its hips are, ahead of where it stood and up,
    /// a share <paramref name="u"/> through the fall, to lie with the hips <paramref name="lying"/> back from where they stood.
    /// </summary>
    public static (float Tip, Vector2 Hips) FallPath(float u, float lying) {
        u = Math.Clamp(u, 0, 1);
        float drop = Math.Clamp((u - FallDrops) / (FallSits - FallDrops), 0, 1), roll = Math.Clamp((u - FallSits) / (FallLies - FallSits), 0, 1);
        float top = FallHips - .05f * Mathf.SmoothStep(0, FallDrops, u);
        float bounce = u > FallSits && u < FallSits + .1f ? .025f * MathF.Sin(MathF.PI * (u - FallSits) / .1f) : 0;
        float up = top - (top - LyingHips) * drop * drop + bounce, back = lying * Mathf.SmoothStep(FallDrops - .05f, FallSits, u);
        return (SittingTip * drop * drop + (90 - SittingTip) * roll * roll, new Vector2(back, up));
    }

    /// <summary>
    /// Where the root of a player's rig is <paramref name="tip"/> radians into a fall backward with the hips at
    /// <paramref name="hips"/>, ahead of where they stood at <paramref name="at"/> facing <paramref name="forward"/> and up: the rig
    /// turns about its feet, so they go where the tipped hips need them.
    /// </summary>
    public static Vector3 FallRoot(Vector3 at, Vector2 forward, float tip, Vector2 hips) =>
        at + Flat(forward) * (hips.X + FallHips * MathF.Sin(tip)) + Vector3.Up * (hips.Y - FallHips * MathF.Cos(tip));

    /// <summary>Where the throat of a player at <paramref name="at"/> facing <paramref name="toward"/> is, <paramref name="downedFor"/> seconds into being knocked down.</summary>
    public static Vector3 Throat(Vector3 at, Vector2 toward, float downedFor) {
        var (tip, hips) = FallPath(downedFor / Seconds, KnockDownSlide - FallHips);
        float back = Mathf.DegToRad(tip);
        var forward = toward.Normalized();
        return FallRoot(at, forward, back, hips) + Flat(forward) * (ThroatAhead * MathF.Cos(back) - ThroatHeight * MathF.Sin(back)) + Vector3.Up * (ThroatHeight * MathF.Cos(back) + ThroatAhead * MathF.Sin(back));
    }

    private static Vector3 Flat(Vector2 v) => new(v.X, 0, v.Y);
}
