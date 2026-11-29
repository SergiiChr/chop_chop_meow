using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The plan of the planked hull, shared by the boat model and its deck clearance.</summary>
internal static class BoatHullPlan {
    internal const float Stern = -1.56f, Bow = 1.65f, Gunwale = .635f;
    internal const float SideRail = .058f, TransomRail = .065f;
    internal const float Reach = 1.72f;
    internal static readonly float[] Stations = [Stern, .. BoatRibs.Stations, Bow];
    internal static readonly float[] Beam = [.445f, .55f, .61f, Gunwale, .63f, .56f, .41f, .23f, .022f];

    // Axes run from stern to bow and right across, as they do on the water.
    private static readonly Vector2[] outline = Outline();
    internal static ReadOnlySpan<Vector2> Corners => outline;

    private static Vector2[] Outline() {
        var corners = new Vector2[2 * Stations.Length];
        for (int i = 0; i < Stations.Length; i++) {
            float endRail = i == 0 ? -TransomRail / 2 : i == Stations.Length - 1 ? SideRail / 2 : 0;
            var edge = new Vector2(Stations[i] + endRail, Beam[i] + SideRail / 2);
            corners[i] = edge;
            corners[^(1 + i)] = new Vector2(edge.X, -edge.Y);
        }
        return corners;
    }
}
