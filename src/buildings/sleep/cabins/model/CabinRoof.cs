using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The plane of a cabin's shed roof in the cabin's own frame, which its walls meet and a worker walks on.</summary>
internal static class CabinRoof {
    public const float RoofPitchDegrees = -9, HalfWidth = 1.45f, HalfDepth = 1.4f;
    public static readonly Vector3 RoofCenter = new(0, 2.68f, -.05f);
    internal const float Pitch = -RoofPitchDegrees * Mathf.Pi / 180;
    /// <summary>How thick the roof's sheets are and how high their corrugations rise, in metres.</summary>
    internal const float Thickness = .06f, Ripple = .018f;

    /// <summary>Where the walls end under the roof at <paramref name="z"/>: inside the sheet, so raised corrugations cannot leave daylight gaps.</summary>
    public static float WallTop(float z) => RoofPlane(z) + (Ripple - Thickness / 2) / MathF.Cos(Pitch);

    /// <summary>How high the top of the roof's sheets is at <paramref name="z"/>.</summary>
    public static float RoofSurface(float z) => RoofPlane(z) + (Ripple + Thickness / 2) / MathF.Cos(Pitch);

    private static float RoofPlane(float z) => RoofCenter.Y + MathF.Tan(Pitch) * (z - RoofCenter.Z);

    private static readonly float GroundHalfDepth = HalfDepth * MathF.Cos(Pitch);

    /// <summary>Whether the roof covers a point on the ground.</summary>
    public static bool Covers(Thing cabin, Vector2 at) {
        var local = (at - cabin.Pos).Rotated(-cabin.Rotation);
        return Math.Abs(local.X) <= HalfWidth && Math.Abs(local.Y - RoofCenter.Z) <= GroundHalfDepth;
    }
}
