using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>The cave system surveyed against the valley's cliff walls and existing wolf den mouths.</summary>
internal static class ValleyCaves {
    private const float Floor = -4, SurveyStep = 4;
    /// <summary>X1, the small entrance at the inland end of the valley.</summary>
    public static readonly Vector2 Entrance = Terrain.Point(32.31f, -11.06f);
    /// <summary>The crumpled diary page and pile on the exposed shoulder beside X1.</summary>
    public static readonly Vector2 Droppings = Entrance + Terrain.Sideways * 1.33f - Terrain.Seaward * 2.08f;
    public static CaveLayout Layout { get; }
    public const float Threshold = .55f;
    public static readonly Vector2 Inward = -Terrain.Sideways;
    public const int EntryPassage = 0;
    public static CaveMouth EntryMouth { get; }
    public static int Campfire { get; }
    public static int Diary { get; }
    public static int FarSide { get; }
    private static readonly int[] deadEnds;
    public static ReadOnlySpan<int> DeadEnds => deadEnds;
    private static readonly CaveMouth[] dens;
    public static ReadOnlySpan<CaveMouth> DenMouths => dens;

    static ValleyCaves() {
        var nodes = new List<Vector3>();
        var passages = new List<CavePassage>();

        // Offsets are metres into the rock from the cliff face at that point along the valley.
        EntryMouth = new(Entrance, Survey(-1, 32.31f, 5));
        Campfire = Survey(-1, 47, 32);
        Diary = Survey(-1, 33, 26);
        FarSide = Survey(1, 24, 51);
        int westLoop = Survey(-1, 52, 20), chamberBack = Survey(-1, 36, 43), upperWest = Survey(-1, 24, 29);
        int diaryBranch = Survey(-1, 31, 18), westSpur = Survey(-1, 43, 13), westSplit = Survey(-1, 49, 16);
        int lowerWestLoop = Survey(-1, 56, 22), lowerWestSplit = Survey(-1, 78, 6);
        int upperEast = Survey(1, 23, 13), eastLoop = Survey(1, 32, 24), eastSplit = Survey(1, 41, 16);
        int inlandDenBranch = Survey(1, 20, 27), eastNearWall = Survey(1, 29, 7), eastLowerSplit = Survey(1, 96, 26);
        dens = new CaveMouth[WolfPatrols.Dens.Length];
        for (int i = 0; i < dens.Length; i++) {
            var den = WolfPatrols.Dens[i];
            int side = Math.Sign(Terrain.Across(den.Mouth));
            dens[i] = new CaveMouth(den.Mouth, Survey(side, Terrain.Along(den.Mouth), 5));
        }
        int den1 = dens[0].Inside, den2 = dens[1].Inside, den3 = dens[2].Inside, den4 = dens[3].Inside, den5 = dens[4].Inside;

        int entry = EntryMouth.Inside;
        passages.Add(new CavePassage(Add(Entrance + Inward * Threshold), entry, CaveHeight.BentOver));
        int toCampfire = passages.Count;
        Track(-1, entry, westSpur, CaveHeight.BentOver);
        Track(-1, westSpur, westSplit, CaveHeight.BentOver);
        Track(-1, westSplit, westLoop, CaveHeight.BentOver);
        Track(-1, westLoop, Campfire, CaveHeight.BentOver);
        West(Campfire, chamberBack);
        West(westLoop, upperWest, new(58, 35), new(54, 52), new(45, 59), new(27, 46));
        West(upperWest, chamberBack);
        West(chamberBack, diaryBranch, new(30, 36), new(30, 27));
        West(diaryBranch, Diary);
        deadEnds = [Survey(-1, 59, 14), Survey(-1, 190, 10), Survey(1, 219, 16)];
        West(westSpur, deadEnds[0], new Vector2(53, 11));
        West(westSplit, lowerWestLoop, new(48, 21), new(53, 28));
        West(lowerWestLoop, den2, new Vector2(62, 18));
        West(lowerWestLoop, den2, new Vector2(57, 13));
        West(den2, lowerWestSplit, new Vector2(68, 7));
        int toLowerValley = passages.Count;
        West(entry, lowerWestSplit, new(47, 7), new(63, 4));
        West(lowerWestSplit, den4, new(97, 6), new(119, 12), new(150, 11));
        West(den4, deadEnds[1], new Vector2(179, 13));
        West(den2, den4, new(70, 27), new(87, 35), new(107, 24), new(131, 28), new(153, 19));

        East(inlandDenBranch, den1);
        East(inlandDenBranch, eastLoop, new Vector2(29, 32));
        East(upperEast, eastLoop);
        East(eastLoop, eastSplit);
        East(upperEast, eastNearWall);
        East(eastSplit, FarSide, new(40, 35), new(34, 45));
        East(eastSplit, den3, new(55, 15), new(68, 9));
        East(den3, den5, new(115, 8), new(138, 12), new(161, 15), new(184, 11));
        East(eastNearWall, eastLowerSplit, new(48, 11), new(62, 18), new(76, 24));
        East(eastLowerSplit, den5, new(117, 27), new(139, 33), new(168, 29), new(194, 22));
        East(den5, deadEnds[2]);
        East(eastLowerSplit, den3, new Vector2(99, 16));

        AroundHead(upperWest, inlandDenBranch, 3, 18);
        AroundHead(diaryBranch, upperEast, 6.5f, 11);
        int toInland = passages.Count;
        AroundHead(entry, eastNearWall, 10, 5);
        CaveForks.Shape(nodes, passages, entry, toCampfire, toLowerValley, toInland);
        Layout = new CaveLayout(nodes.ToArray(), passages.ToArray(), [Campfire, Diary, FarSide, den1, den2, den3, den4, den5]);

        int Add(Vector2 ground) {
            nodes.Add(new Vector3(ground.X, Floor, ground.Y));
            return nodes.Count - 1;
        }
        int Survey(int side, float along, float offset) => Add(InRock(side, new Vector2(along, offset)));
        Vector2 SurveyOf(int side, int node) {
            var ground = Ground(nodes[node]);
            float along = Terrain.Along(ground);
            return new Vector2(along, side * Terrain.Across(ground) - Terrain.HalfWidth(along, side));
        }
        void West(int from, int to, params Vector2[] bends) => Track(-1, from, to, CaveHeight.FullHeight, bends);
        void East(int from, int to, params Vector2[] bends) => Track(1, from, to, CaveHeight.FullHeight, bends);
        void Track(int side, int from, int to, CaveHeight height, params Vector2[] bends) {
            var points = new List<Vector2>();
            var prev = SurveyOf(side, from);
            foreach (var next in bends) {
                Append(points, prev, next, side);
                prev = next;
            }
            Append(points, prev, SurveyOf(side, to), side);
            Join(from, to, points, height);
        }
        void AroundHead(int from, int to, float along, float offset) {
            var points = new List<Vector2>();
            var westEnd = new Vector2(13, offset);
            var eastStart = InRock(1, westEnd);
            var westCap = Terrain.Point(along, Terrain.Across(InRock(-1, westEnd)) * .7f);
            var eastCap = Terrain.Point(along, Terrain.Across(eastStart) * .7f);
            Append(points, SurveyOf(-1, from), westEnd, -1);
            Append(points, points[^1], westCap, 0);
            Append(points, westCap, eastCap, 0);
            Append(points, eastCap, eastStart, 0);
            Append(points, westEnd, SurveyOf(1, to), 1);
            Join(from, to, points, CaveHeight.FullHeight);
        }
        void Join(int from, int to, List<Vector2> points, CaveHeight height) {
            bool denFrom = Array.Exists(dens, den => den.Inside == from);
            bool denTo = Array.Exists(dens, den => den.Inside == to);
            var end = Ground(nodes[to]);
            points[^1] = end;
            var distanceToEnd = new float[points.Count];
            for (int i = points.Count - 2; i >= 0; i--)
                distanceToEnd[i] = distanceToEnd[i + 1] + points[i].DistanceTo(points[i + 1]);
            int last = from;
            float walked = 0;
            for (int i = 0; i < points.Count; i++) {
                var point = points[i];
                float length = Ground(nodes[last]).DistanceTo(point);
                if (length < .001f) continue;
                int next = i == points.Count - 1 ? to : Add(point);
                bool crawl = (denFrom && walked < CaveLayout.GrowlDistance) || (denTo && distanceToEnd[i] < CaveLayout.GrowlDistance);
                passages.Add(new CavePassage(last, next, crawl ? CaveHeight.Crawling : height));
                last = next;
                walked += length;
            }
        }
    }

    public static Vector2 Ground(Vector3 node) => new(node.X, node.Z);
    private static Vector2 InRock(int side, Vector2 survey) =>
        Terrain.Point(survey.X, side * (Terrain.HalfWidth(survey.X, side) + survey.Y));

    private static void Append(List<Vector2> points, Vector2 a, Vector2 b, int side) {
        int segments = Math.Max(1, (int)MathF.Ceiling(a.DistanceTo(b) / SurveyStep));
        for (int i = 1; i <= segments; i++) {
            var sample = a.Lerp(b, (float)i / segments);
            points.Add(side == 0 ? sample : InRock(side, sample));
        }
    }
}
