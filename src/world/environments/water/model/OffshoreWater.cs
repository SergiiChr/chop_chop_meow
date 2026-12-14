using Godot;

namespace ChopChopMeow;

/// <summary>Where the sea rises past the island and the ferry lanes, in metres down the valley's line out to sea.</summary>
internal static class OffshoreWater {
    internal const float WarningLine = 337, FullSwellLine = 351, NavigationEnd = 377;
    internal const float HighestWaveScale = 5;

    internal static bool WarnsAt(Vector2 at) => Terrain.Along(at) >= WarningLine;
    /// <summary>Whether the centre of a hull has reached its limit. Route planners check every leg against the same line.</summary>
    internal static bool IsDangerous(Vector2 at, float hullLimit) => Terrain.Along(at) >= hullLimit;

    internal static float WaveScale(Vector2 at) =>
        Mathf.Lerp(1, HighestWaveScale, Mathf.SmoothStep(WarningLine, FullSwellLine, Terrain.Along(at)));
}
