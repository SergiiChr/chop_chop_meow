using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The sheet-metal roof dimensions shared by the cabin model and the rain cover it gives.</summary>
internal static class CabinRoof {
    public const float PitchDegrees = -9, CenterDepth = -.05f, HalfWidth = 1.45f, HalfDepth = 1.4f;
    private static readonly float GroundHalfDepth = HalfDepth * MathF.Cos(Mathf.DegToRad(PitchDegrees));

    public static bool Covers(Thing cabin, Vector2 at) {
        var local = (at - cabin.Pos).Rotated(-cabin.Rotation);
        return Math.Abs(local.X) <= HalfWidth && Math.Abs(local.Y - CenterDepth) <= GroundHalfDepth;
    }
}
