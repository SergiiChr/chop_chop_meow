using Godot;

namespace ChopChopMeow;

/// <summary>Where the sea rises past the island and the ferry lanes, in metres down the valley's line out to sea.</summary>
internal static class OffshoreWater {
    internal const float WarningLine = 337, FullSwellLine = 351, NavigationEnd = 377;
    internal const float HighestWaveScale = 1.55f, CrestSharpness = .28f;
    /// <summary>Direction in x and y, height in z, and wavelength in w for the offshore waves.</summary>
    internal static readonly Vector4 Swell = new(-1, -.20f, .44f, 4.9f), CrossSwell = new(-.12f, -1, .20f, 3.4f), Chop = new(.65f, -1, .11f, 2.25f);

    internal static bool WarnsAt(Vector2 at) => Terrain.Along(at) >= WarningLine;
    /// <summary>Whether the centre of a hull has reached its limit. Route planners check every leg against the same line.</summary>
    internal static bool IsDangerous(Vector2 at, float hullLimit) => Terrain.Along(at) >= hullLimit;

    internal static float SwellShare(Vector2 at) => Mathf.SmoothStep(WarningLine, FullSwellLine, Terrain.Along(at));
}
