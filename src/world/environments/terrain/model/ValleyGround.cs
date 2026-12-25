using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>The metre-spaced ground heights drawn by Terrain3D, including mountains and water beds.</summary>
internal static class ValleyGround {
    internal const int RegionSize = 256, First = -RegionSize, End = 2 * RegionSize;
    internal const float Highest = 69;
    internal const float HollowReach = 2.6f;
    internal static readonly int HollowSamples = Mathf.CeilToInt(HollowReach) + 1;
    private const float HollowHeight = .5f, HollowFloor = .05f, HollowRise = 7;

    private const int Span = End - First;
    private static readonly float[] Heights = NewHeights();

    private static float[] NewHeights() {
        var heights = new float[Span * Span];
        Array.Fill(heights, float.NaN);
        return heights;
    }

    internal static float Sample(int x, int z) {
        if (x < First || x >= End || z < First || z >= End) return 0;
        ref float height = ref Heights[(z - First) * Span + x - First];
        if (!float.IsNaN(height)) return height;
        return height = HeightAt(new Vector2(x, z));
    }

    internal static float HeightAt(Vector2 at) =>
        Math.Max(0, MountainShape.Height(at) - .03f) * (1 - ValleyCaves.MouthWay(at)) - Terrain.FloorDepth(at);

    /// <summary>The middle of the bowl a blast leaves in the foot of the mountain where a den stood.</summary>
    internal static Vector2 HollowMiddle(Den den) {
        var mouth = den.Mouth;
        var inward = -new Vector2(Terrain.FromMountains(mouth + Vector2.Right * .1f) - Terrain.FromMountains(mouth - Vector2.Right * .1f),
            Terrain.FromMountains(mouth + Vector2.Down * .1f) - Terrain.FromMountains(mouth - Vector2.Down * .1f)).Normalized();
        var middle = mouth;
        for (int step = 0; step < 80 && HeightAt(middle) < HollowHeight; step++) middle += inward * .1f;
        return middle;
    }

    internal static float HollowHeightAt(Vector2 middle, int x, int z) {
        float far = new Vector2(x, z).DistanceTo(middle) / HollowReach;
        return Math.Min(Sample(x, z), HollowFloor + HollowRise * far * far * far * far);
    }

    internal static float StairCutHeight(Vector2 at, float original, List<MountainStairSegment> cuts) {
        // The crater floor already meets the last tread. Keep its terrain and shadow heights together.
        if (VolcanoCrater.FloorAt(at).HasValue) return original;
        float rock = original;
        foreach (var segment in cuts)
            if (segment.Base.DistanceSquaredTo(at) < MountainStairSegment.CutReach * MountainStairSegment.CutReach)
                rock = Math.Min(rock, segment.CutHeight(at, original));
        return rock;
    }

    /// <summary>Fits the tunnel rim to the metre-spaced height samples beneath the valley cliff.</summary>
    internal static float CliffHeight(Vector2 at) {
        int x = Mathf.FloorToInt(at.X), z = Mathf.FloorToInt(at.Y);
        return Mathf.Lerp(Mathf.Lerp(Sample(x, z), Sample(x + 1, z), at.X - x),
            Mathf.Lerp(Sample(x, z + 1), Sample(x + 1, z + 1), at.X - x), at.Y - z);
    }
}
