using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The sandbar offshore. The same slope that rises through the drawn sea defines where a boat can land.</summary>
internal static class SandIsland {
    internal static readonly Vector2 Centre = Terrain.Point(285, -1);
    private const float Skirt = 12;

    /// <summary>Signed metres inland of the island's irregular shoreline.</summary>
    private static float Inland(Vector2 delta) {
        float angle = MathF.Atan2(delta.Y, delta.X);
        float radius = 5.8f + .65f * MathF.Sin(3 * angle + .9f) + .3f * MathF.Cos(5 * angle);
        return radius - delta.Length();
    }

    internal static bool NearShore(Vector2 p) => p.DistanceSquaredTo(Centre) < 49;

    internal static bool Dry(Vector2 p) {
        var delta = p - Centre;
        return NearShore(p) && Inland(delta) >= .95f;
    }

    /// <summary>The sand slopes up from the sea floor into a low dune with a dry, gently rounded crown.</summary>
    internal static float Bed(Vector2 p, float floorDepth) {
        var delta = p - Centre;
        if (delta.LengthSquared() >= Skirt * Skirt) return floorDepth;
        return Math.Min(floorDepth, -Height(p));
    }

    /// <summary>A shallow tidal shelf encircles the island's rounded crown.</summary>
    internal static float Height(Vector2 p) {
        float inland = Inland(p - Centre);
        const float shelf = 2.6f, rim = .032f, grade = .145f;
        if (inland < 0) return rim + inland * 1.28f;
        if (inland < shelf) return rim + inland * grade;
        return rim + shelf * grade + .77f * (1 - MathF.Exp(-.95f * (inland - shelf)));
    }
}
