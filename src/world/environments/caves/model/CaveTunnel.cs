using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>One passage between two places of the cave: its middle line as bends about half a metre apart.</summary>
internal sealed class CaveTunnel {
    private const float Spacing = .5f;
    /// <summary>Metres over which a passage opens up or closes in where it meets a taller or lower one.</summary>
    private const float Flare = 1.6f;

    public int From { get; }
    public int To { get; }
    public CaveStance Stance { get; }
    /// <summary>A room keeps the width it was given and does not wander.</summary>
    public bool Room { get; }
    public CaveBend[] Bends { get; }
    /// <summary>Metres between one bend and the next.</summary>
    public float Step { get; }
    public float Length => Step * (Bends.Length - 1);

    /// <summary>Half the floor's width and the ceiling's height for each way of moving.</summary>
    public static (float HalfWidth, float Ceiling) Size(CaveStance stance) => stance switch {
        CaveStance.Crawling => (.40f, .80f),
        CaveStance.Bent => (.72f, 1.35f),
        _ => (1.05f, 2.5f),
    };

    public static CaveStance StanceUnder(float ceiling) =>
        ceiling < 1.05f ? CaveStance.Crawling : ceiling < 1.8f ? CaveStance.Bent : CaveStance.Standing;

    /// <summary>
    /// A passage along <paramref name="line"/>, wandering a little, that takes the sizes given at its two ends.
    /// Its first <paramref name="roofed"/> metres keep their rock roof, as a way in from outside needs.
    /// </summary>
    public CaveTunnel(int from, int to, CaveStance stance, ReadOnlySpan<Vector3> line,
            (float HalfWidth, float Ceiling) fromSize, (float HalfWidth, float Ceiling) toSize, int seed, float roofed = 0) {
        (From, To, Stance) = (from, to, stance);
        var path = Resample(Smooth(line));
        Step = PathLength(path) / (path.Length - 1);
        var (width, ceiling) = Size(stance);
        float length = Step * (path.Length - 1);
        Bends = new CaveBend[path.Length];
        for (int i = 0; i < path.Length; i++) {
            float metres = i * Step;
            var ahead = path[Math.Min(i + 1, path.Length - 1)] - path[Math.Max(i - 1, 0)];
            var across = new Vector3(-ahead.Z, 0, ahead.X).Normalized();
            float settled = Mathf.SmoothStep(0, 3, metres) * Mathf.SmoothStep(0, 3, length - metres);
            float wander = .32f * width * CaveNoise.Line(metres / 5.5f, seed) * settled;
            float w = width * (1 + .13f * CaveNoise.Line(metres / 2.3f, seed + 1));
            float h = ceiling * (1 + .10f * CaveNoise.Line(metres / 3.1f, seed + 2));
            float start = Mathf.SmoothStep(0, Flare, metres), end = Mathf.SmoothStep(0, Flare, length - metres);
            w = Mathf.Lerp(toSize.HalfWidth, Mathf.Lerp(fromSize.HalfWidth, w, start), end);
            h = Mathf.Lerp(toSize.Ceiling, Mathf.Lerp(fromSize.Ceiling, h, start), end);
            Bends[i] = new CaveBend(path[i] + across * wander, w, h, roofed > 0 ? 1 - Mathf.SmoothStep(roofed - 2, roofed, metres) : 0);
        }
    }

    /// <summary>A room: a straight stretch with its own width at each end and one ceiling.</summary>
    public CaveTunnel(int from, int to, Vector3 start, Vector3 end, float startHalfWidth, float endHalfWidth, float ceiling) {
        (From, To, Stance, Room) = (from, to, CaveStance.Standing, true);
        int pieces = Math.Max(1, Mathf.CeilToInt(start.DistanceTo(end) / Spacing));
        Step = start.DistanceTo(end) / pieces;
        Bends = new CaveBend[pieces + 1];
        for (int i = 0; i <= pieces; i++) {
            float t = i / (float)pieces;
            Bends[i] = new CaveBend(start.Lerp(end, t), Mathf.Lerp(startHalfWidth, endHalfWidth, t), ceiling);
        }
    }

    /// <summary>The floor's middle at a distance along the passage.</summary>
    public Vector3 At(float metres) {
        float at = Math.Clamp(metres / Step, 0, Bends.Length - 1);
        int i = Math.Min((int)at, Bends.Length - 2);
        return Bends[i].Floor.Lerp(Bends[i + 1].Floor, at - i);
    }

    /// <summary>A curve through every point of a line, with a point every tenth of a metre or so.</summary>
    private static List<Vector3> Smooth(ReadOnlySpan<Vector3> line) {
        var fine = new List<Vector3>();
        for (int i = 0; i < line.Length - 1; i++) {
            var before = i == 0 ? line[0] * 2 - line[1] : line[i - 1];
            var after = i + 2 < line.Length ? line[i + 2] : line[i + 1] * 2 - line[i];
            int pieces = Math.Max(2, Mathf.CeilToInt(line[i].DistanceTo(line[i + 1]) / .1f));
            for (int n = 0; n < pieces; n++)
                fine.Add(line[i].CubicInterpolate(line[i + 1], before, after, n / (float)pieces));
        }
        fine.Add(line[^1]);
        return fine;
    }

    private static float PathLength(IReadOnlyList<Vector3> path) {
        float length = 0;
        for (int i = 1; i < path.Count; i++) length += path[i - 1].DistanceTo(path[i]);
        return length;
    }

    /// <summary>The same curve as points an equal distance apart.</summary>
    private static Vector3[] Resample(List<Vector3> fine) {
        float length = PathLength(fine);
        int pieces = Math.Max(1, Mathf.CeilToInt(length / Spacing));
        var path = new Vector3[pieces + 1];
        float step = length / pieces, covered = 0;
        int from = 0;
        path[0] = fine[0];
        for (int i = 1; i < pieces; i++) {
            float want = i * step;
            // Step past every fine piece that ends before the wanted distance.
            while (from < fine.Count - 2 && covered + fine[from].DistanceTo(fine[from + 1]) < want) {
                covered += fine[from].DistanceTo(fine[from + 1]);
                from++;
            }
            float piece = fine[from].DistanceTo(fine[from + 1]);
            path[i] = fine[from].Lerp(fine[from + 1], piece > 0 ? Math.Clamp((want - covered) / piece, 0, 1) : 0);
        }
        path[pieces] = fine[^1];
        return path;
    }
}
