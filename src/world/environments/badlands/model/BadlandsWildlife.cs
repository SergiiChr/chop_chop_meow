using System;
using System.Linq;
using Godot;

namespace ChopChopMeow;

internal enum WildlifeKind { Deer, Boar }

/// <summary>One animal's place, facing and distance walked on its route at a particular world time.</summary>
internal readonly record struct BadlandsAnimal(WildlifeKind Kind, Vector2 Position, Vector2 Heading, double Distance,
    bool Antlers, BoarMode Mode = BoarMode.Roaming, float EndsAt = 0);

/// <summary>Deer and boars follow dry-ground routes with different starting places on the world's shared clock.</summary>
internal static class BadlandsWildlife {
    private static readonly Route MouthMeadow = new(
        new(-10, 16), new(-7, 24), new(-16, 31), new(-24, 24), new(-19, 17));
    private static readonly Route NearBend = new(
        new(-1, 31), new(4, 25), new(14, 24), new(18, 29), new(9, 33));
    private static readonly Route NearRiverbank = new(
        new(18, 54), new(29, 58), new(36, 64), new(29, 72), new(17, 67));
    private static readonly Route WestTerrace = new(
        new(-27, 69), new(-37, 80), new(-46, 94), new(-28, 103), new(-17, 87));
    private static readonly Route EastTerrace = new(
        new(27, 105), new(48, 109), new(60, 124), new(54, 145), new(31, 137));
    private static readonly Route MiddleFlats = new(
        new(-19, 129), new(-26, 147), new(-20, 170), new(-3, 177), new(9, 150));
    private static readonly Route UpperFlats = new(
        new(12, 178), new(35, 181), new(42, 201), new(35, 216), new(14, 206));
    private static readonly Route NorthBasin = new(
        new(-42, 273), new(-35, 281), new(-21, 281), new(-11, 287), new(-16, 299), new(-34, 293));

    private static readonly (WildlifeKind Kind, Route Route, double Pace, double Start, bool Antlers)[] Animals = [
        (WildlifeKind.Deer, MouthMeadow, 1.05, 8, true), (WildlifeKind.Deer, MouthMeadow, 1.05, 13, false),
        (WildlifeKind.Boar, NearBend, .81, 3, false), (WildlifeKind.Boar, NearBend, .81, 8, false),
        (WildlifeKind.Boar, NearRiverbank, .79, 9, false), (WildlifeKind.Boar, NearRiverbank, .79, 14, false),
        (WildlifeKind.Deer, WestTerrace, 1.15, 12, false), (WildlifeKind.Deer, WestTerrace, 1.15, 19, false),
        (WildlifeKind.Boar, EastTerrace, .89, 0, false), (WildlifeKind.Boar, EastTerrace, .89, 8, false),
        (WildlifeKind.Deer, MiddleFlats, 1.13, 3, true), (WildlifeKind.Deer, MiddleFlats, 1.13, 9, false),
        (WildlifeKind.Boar, UpperFlats, .84, 20, false), (WildlifeKind.Deer, NorthBasin, 1.1, 4, true),
        (WildlifeKind.Deer, NorthBasin, 1.1, 10, false),
    ];

    public static int Count => Animals.Length;

    private static readonly int[] Boars = Enumerable.Range(0, Count).Where(IsBoar).ToArray();
    internal static ReadOnlySpan<int> BoarIndices => Boars;
    internal static bool IsBoar(int index) => (uint)index < Count && Animals[index].Kind == WildlifeKind.Boar;
    internal static double Travel(int index, float seconds) => Animals[index].Pace * seconds;

    public static BadlandsAnimal At(int index, float time) => Along(index, Travel(index, time) + Animals[index].Start);

    internal static BadlandsAnimal Along(int index, double distance) {
        var (kind, route, _, _, antlers) = Animals[index];
        var (position, heading) = route.At(distance);
        return new(kind, position, heading, distance, antlers);
    }

    /// <summary>Where the route puts a hoof offset to one side when the body has gone a given distance.</summary>
    public static (Vector2 Position, Vector2 Heading) FootAt(int index, double distance, float across) {
        var (position, heading) = Animals[index].Route.At(distance);
        return (position + new Vector2(heading.Y, -heading.X) * across, heading);
    }

    /// <summary>A smooth loop measured in metres, so every stride covers the same distance through turns.</summary>
    private sealed class Route {
        private const int StepsPerBend = 16;
        private readonly Vector2[] points;
        private readonly Vector2[] headings;
        private readonly float[] distances;

        public Route(params Vector2[] bends) {
            for (int i = 0; i < bends.Length; i++) bends[i] = BadlandsTerrain.Point(bends[i].X, bends[i].Y);
            points = new Vector2[bends.Length * StepsPerBend + 1];
            headings = new Vector2[points.Length];
            distances = new float[points.Length];
            for (int i = 0; i < bends.Length; i++) {
                var a = bends[(i + bends.Length - 1) % bends.Length];
                var b = bends[i];
                var c = bends[(i + 1) % bends.Length];
                var d = bends[(i + 2) % bends.Length];
                for (int step = 0; step < StepsPerBend; step++) {
                    float t = (float)step / StepsPerBend;
                    int point = i * StepsPerBend + step;
                    points[point] = b.CubicInterpolate(c, a, d, t);
                }
            }
            points[^1] = points[0];
            for (int i = 0; i < points.Length - 1; i++) {
                var before = points[i == 0 ? points.Length - 2 : i - 1];
                headings[i] = (points[i + 1] - before).Normalized();
                distances[i + 1] = distances[i] + points[i].DistanceTo(points[i + 1]);
            }
            headings[^1] = headings[0];
        }

        public (Vector2 Position, Vector2 Heading) At(double distance) {
            float along = (float)(distance % distances[^1]);
            if (along < 0) along += distances[^1];
            int next = Array.BinarySearch(distances, along);
            if (next >= 0) return (points[next], headings[next]);
            next = ~next;
            int last = next - 1;
            float way = (along - distances[last]) / (distances[next] - distances[last]);
            return (points[last].Lerp(points[next], way), headings[last].Lerp(headings[next], way).Normalized());
        }
    }
}
