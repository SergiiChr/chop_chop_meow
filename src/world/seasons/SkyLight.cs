using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The direction toward the sun or moon, shared by daylight shadows and the server's exposure checks.</summary>
internal readonly record struct SkyLight(Vector3 Direction, float Height, bool Moon) {
    private static readonly Vector2 NoonHeading = new Vector2(1, -.45f).Normalized();

    internal static float ArcAt(float dayPhase, float sunset) =>
        dayPhase >= sunset ? (dayPhase - sunset) / (1 - sunset) : dayPhase / sunset;

    internal static SkyLight At(float dayPhase, float sunset) {
        bool moon = dayPhase >= sunset;
        float arc = ArcAt(dayPhase, sunset);
        float height = MathF.Sin(MathF.PI * arc);
        float swing = Mathf.DegToRad(Mathf.Lerp(-75, 75, arc));
        float elevation = Mathf.DegToRad(Mathf.Lerp(18, moon ? 35 : 40, height));
        var heading = NoonHeading.Rotated(swing);
        return new(new Vector3(-heading.X * MathF.Cos(elevation), MathF.Sin(elevation), -heading.Y * MathF.Cos(elevation)), height, moon);
    }
}
