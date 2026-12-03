using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The trail over the hills between the valley and the Badlands, cut into both regions' ground at the same height.
/// The hill stands steep on its far side and is cut low on the side the camera looks from, so a player on it stays in view.
/// </summary>
public static class PassTerrain {
    /// <summary>Metres from the middle of the trail's floor to its edge.</summary>
    public const float HalfWidth = 2.05f;
    /// <summary>The trail's ends, where its floor meets the valley's and the Badlands' ground.</summary>
    public static readonly Vector2 ValleyEnd = new(27, 13), BadlandsEnd = new(40, -45);
    /// <summary>Where along the trail the view changes from the valley's ground to the Badlands'.</summary>
    public const float ViewSeam = -22;
    /// <summary>Where along the world's Y the trail is highest.</summary>
    internal const float CrestAt = -13;
    /// <summary>How high the trail is there.</summary>
    private const float CrestHeight = 8.25f;
    /// <summary>How far the level floor reaches from the middle, how far the far side's rock takes to stand up, and how far past its ends the cut dies away.</summary>
    private const float FloorReach = HalfWidth + 1.3f, FarReach = 7.2f, EndFade = 4;
    /// <summary>On the camera's side a low bank edges the floor, and the hill rises this much a metre beyond it.</summary>
    private const float Bank = 1.2f, BankWidth = .8f, NearSlope = .35f;

    /// <summary>Whether a point is on the trail's floor, whatever rock stands on it.</summary>
    public static bool Contains(Vector2 at) =>
        at.Y >= BadlandsEnd.Y && at.Y <= ValleyEnd.Y && Math.Abs(at.X - Centre(at.Y)) < HalfWidth;

    /// <summary>The height of the trail's floor.</summary>
    public static float Height(Vector2 at) => CrestHeight * (1 - Mathf.SmoothStep(CrestAt, ValleyEnd.Y, at.Y))
        * Mathf.SmoothStep(BadlandsEnd.Y, CrestAt, at.Y);

    /// <summary>The middle of the trail at a distance along the world's Y, which it follows.</summary>
    public static float Centre(float y) => Mathf.Lerp(BadlandsEnd.X, ValleyEnd.X, Mathf.SmoothStep(BadlandsEnd.Y, ValleyEnd.Y, y));

    /// <summary>The height of a region's <paramref name="ground"/> with the trail cut into it.</summary>
    internal static float Carve(Vector2 at, float ground) {
        if (at.Y <= BadlandsEnd.Y - EndFade || at.Y >= ValleyEnd.Y + EndFade) return ground;
        float side = at.X - Centre(at.Y), floor = Height(at);
        float along = Mathf.SmoothStep(BadlandsEnd.Y - EndFade, BadlandsEnd.Y, at.Y) * (1 - Mathf.SmoothStep(ValleyEnd.Y, ValleyEnd.Y + EndFade, at.Y));
        if (side > FloorReach) {
            // The camera's side: never higher than a low bank and a gentle rise behind it.
            float rise = Bank * Mathf.SmoothStep(FloorReach, FloorReach + BankWidth, side) + NearSlope * Math.Max(0, side - FloorReach - BankWidth);
            return Mathf.Lerp(ground, Math.Min(ground, floor + rise), along);
        }
        float ragged = FarReach + .55f * MathF.Sin(at.Y * .61f) + .33f * MathF.Sin(at.Y * 1.37f + at.X * .46f);
        return Mathf.Lerp(ground, floor, (1 - Mathf.SmoothStep(FloorReach, ragged, -side)) * along);
    }
}
