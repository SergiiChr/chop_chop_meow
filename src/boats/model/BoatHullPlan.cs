using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>The plan of the finished hull, shared by the boat model and its deck clearance.</summary>
internal static class BoatHullPlan {
    internal const float Stern = -1.56f, Bow = 1.65f, Gunwale = .635f;
    /// <summary>How high the hull floats over still water, and its floor over the hull's own base, in metres.</summary>
    internal const float Freeboard = .063f, FloorTop = .027f;
    internal const float SideRail = .058f, TransomRail = .065f, SternpostWidth = .10f, StemWidth = .075f;
    internal const float OarlockZ = -.61f;
    internal static readonly Vector3 OarlockBlock = new(.08f, .07f, .15f);
    internal static readonly float[] Stations = [Stern, .. BoatRibs.Stations, Bow];
    internal static readonly float[] Beam = [.445f, .55f, .61f, Gunwale, .63f, .56f, .41f, .23f, .022f];

    // Axes run from stern to bow and right across, as they do on the water.
    private static readonly Vector2[] outline = Outline();
    internal static ReadOnlySpan<Vector2> Corners => outline;
    internal static readonly float Reach = outline.Max(point => point.Length());

    private static Vector2[] Outline() {
        var points = new List<Vector2>();
        // The sea rises at most .14 m between samples 2.2 m apart along the keel and 1.12 m across.
        // These slopes bound the pitch and roll at every heading and wave phase.
        float pitch = MathF.Atan(.14f / 2.2f), roll = MathF.Atan(.14f / 1.12f);
        // A corner reaches furthest when it tips level with the pivot, or when the wave reaches its steepest slope.
        static float Furthest(float horizontal, float vertical, float maxAngle) {
            float angle = Math.Min(MathF.Atan2(vertical, horizontal), maxAngle);
            return horizontal * MathF.Cos(angle) + vertical * MathF.Sin(angle);
        }
        void Section(float station, float halfDepth, float halfBeam, float height) {
            float side = Furthest(halfBeam, height, roll);
            float rolledHeight = Furthest(height, halfBeam, roll);
            float fore = Furthest(station + halfDepth, rolledHeight, pitch);
            float aft = -Furthest(halfDepth - station, rolledHeight, pitch);
            points.Add(new(fore, side));
            points.Add(new(fore, -side));
            points.Add(new(aft, side));
            points.Add(new(aft, -side));
        }
        for (int i = 0; i < Stations.Length; i++) Section(Stations[i], SideRail / 2, Beam[i] + SideRail / 2, .58f);
        Section(Stern, TransomRail / 2, Beam[0], .57f);
        Section(Stern, SternpostWidth / 2, SternpostWidth / 2, .38f);
        Section(Bow, StemWidth / 2, StemWidth / 2, .60f);
        Section(OarlockZ, OarlockBlock.Z / 2, Gunwale + OarlockBlock.X / 2, .57f);
        // Leave room to swing the square stern away from a rail after backing straight up to it.
        float sternSwing = points.Where(point => point.X < 0).Max(point => point.Length());
        points.Add(new(-sternSwing, 0));
        // Godot closes the polygon by repeating its first corner. The clearance check closes it itself.
        return Geometry2D.ConvexHull(points.ToArray())[..^1];
    }
}
