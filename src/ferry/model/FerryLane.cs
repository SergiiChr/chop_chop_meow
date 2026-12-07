using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The way a ferry sails between its landing and the open sea.
/// It leaves straight off the landing, then bends to run down the valley's line out to sea, keeping clear of the sand island.
/// </summary>
internal sealed class FerryLane {
    /// <summary>Metres the lane runs straight out from the landing, and how far past them the bend reaches out to sea.</summary>
    private const float Straight = 8, BendReach = 54;
    /// <summary>Metres across the valley a lane keeps from the middle of the sand island.</summary>
    private const float IslandBerth = 26;
    private const int Samples = 48;
    private readonly Vector2[] bend = new Vector2[Samples + 1];
    private readonly float[] reach = new float[Samples + 1];
    internal Vector2 Dock { get; }
    internal Vector2 Seaward { get; }
    /// <summary>Metres from the landing to the far end of the lane.</summary>
    internal float End => reach[Samples];

    internal FerryLane(Vector2 dock, Vector2 seaward) {
        Dock = dock; Seaward = seaward;
        var from = dock + seaward * Straight;
        float island = Terrain.Across(SandIsland.Centre), aside = Terrain.Across(from) - island;
        // Lanes that would run into the island swing out to its nearer side, each staying on its own side of the next.
        float clear = Math.Max(Math.Abs(aside), IslandBerth + Math.Abs(aside) / 2) * (aside < 0 ? -1 : 1);
        var far = Terrain.Point(Terrain.Along(from) + BendReach, island + clear);
        Vector2 leaving = from + seaward * 6, arriving = far - Terrain.Seaward * 20;
        float length = Straight;
        for (int i = 0; i <= Samples; i++) {
            float t = (float)i / Samples;
            bend[i] = from.BezierInterpolate(leaving, arriving, far, t);
            if (i > 0) length += bend[i].DistanceTo(bend[i - 1]);
            reach[i] = length;
        }
    }

    /// <summary>Where a ferry <paramref name="outward"/> metres out along the lane lies, and the way its bow points: back at the landing.</summary>
    internal (Vector2 At, Vector2 Bow) Pose(float outward) {
        if (outward <= Straight) return (Dock + Seaward * Math.Max(0, outward), -Seaward);
        int next = 1;
        while (next < Samples && reach[next] < outward) next++;
        float span = reach[next] - reach[next - 1];
        var at = bend[next - 1].Lerp(bend[next], span > 0 ? Math.Clamp((outward - reach[next - 1]) / span, 0, 1) : 0);
        return (at, (bend[next - 1] - bend[next]).Normalized());
    }
}
