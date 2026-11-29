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

    internal static bool Dry(Vector2 p) {
        var delta = p - Centre;
        return delta.LengthSquared() < 49 && Inland(delta) >= .95f;
    }

    /// <summary>The sand slopes up from the sea floor into a low dune with a dry, gently rounded crown.</summary>
    internal static float Bed(Vector2 p, float floorDepth) {
        var delta = p - Centre;
        if (delta.LengthSquared() >= Skirt * Skirt) return floorDepth;
        float inland = Inland(delta);
        float height = inland > 0 ? .11f + 1.07f * (1 - MathF.Exp(-.65f * inland)) : .11f + inland * 1.28f;
        return Math.Min(floorDepth, -height);
    }
}
