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
        FarSide = At(0, 60);
        int westLoop = At(58, -73), chamberBack = At(31, -56), upperWest = At(18, -65);
        int diaryBranch = At(23, -31), westSpur = At(34, -28), westSplit = At(41, -39);
        int lowerWestLoop = At(59, -48), lowerWestSplit = At(79, -34);
        int upperEast = At(-8, 1), eastLoop = At(34, 40), eastSplit = At(44, 41);
        int inlandDenBranch = At(21, 36), eastNearWall = At(7, -3), eastLowerSplit = AtPoint(Ridge(100, 1, 3.2f));
        dens = new CaveMouth[WolfPatrols.Dens.Length];
        ReadOnlySpan<float> denDepths = [16, 8, 14, 5, 5];
        for (int i = 0; i < dens.Length; i++) {
            var den = WolfPatrols.Dens[i];
            int side = Math.Sign(Terrain.Across(den.Mouth));
            dens[i] = new CaveMouth(den.Mouth, Survey(side, Terrain.Along(den.Mouth), denDepths[i]));
        }
        int den1 = dens[0].Inside, den2 = dens[1].Inside, den3 = dens[2].Inside, den4 = dens[3].Inside, den5 = dens[4].Inside;

        int entry = EntryMouth.Inside;
        deadEnds = [At(43, -29), Survey(-1, 190, 10), Survey(1, 219, 16)];
        passages.Add(new CavePassage(Add(Entrance + Inward * Threshold), entry, CaveHeight.BentOver));

        // The low X1 route follows the outside of the chamber before it reaches the campfire.
        int toCampfire = passages.Count;
        RouteAtHeight(entry, westSpur, CaveHeight.BentOver);
        RouteAtHeight(westSpur, westSplit, CaveHeight.BentOver);
        RouteAtHeight(westSplit, westLoop, CaveHeight.BentOver, new(46, -46), new(56, -54), new(63, -61), new(63, -67));
        passages.Add(new(westLoop, Campfire, CaveHeight.BentOver));
        passages.Add(new(Campfire, chamberBack, CaveHeight.FullHeight));
        Route(westLoop, upperWest, new(52, -84), new(37, -91), new(24, -84));
        Route(upperWest, chamberBack);
        Route(chamberBack, diaryBranch, new(24, -51), new(20, -42));
        Route(diaryBranch, Diary, new Vector2(29, -33));
        Route(westSpur, deadEnds[0]);

        // Two approaches join at Den 2. The spur and the route down from X1 pass clear of them.
        Route(westSplit, lowerWestLoop, new(48, -43), new(54, -48), new(57, -50));
        Route(lowerWestLoop, den2, new(53, -42), new(49, -38.8f), new(51.5f, -36.2f));
        Route(lowerWestLoop, den2, new(64, -53), new(70, -47), new(64, -43.5f), new(57, -42));
        Route(den2, lowerWestSplit, new(62, -34.4f), new(71, -35.4f));
        int toLowerValley = passages.Count;
        Route(entry, lowerWestSplit, Ridge(40, -1, 2.4f), Ridge(48, -1, 2.4f), Ridge(56, -1, 2.4f),
            Ridge(64, -1, 2.4f), Ridge(73, -1, 3.7f));
        Route(lowerWestSplit, den4, Ridge(97, -1, 6), Ridge(119, -1, 12), Ridge(150, -1, 11));
        Route(den2, den4, new(63, -37.5f), new(73, -43), new(91, -60), new(121, -70), new(146, -71), new(163, -66));
        Route(den4, deadEnds[1], Ridge(179, -1, 13));

        // The inland curve runs above the two shorter cross-links in the rock behind the valley.
        Route(upperWest, inlandDenBranch, new(3, -56), new(-12, -39), new(-27, -18), new(-30, 4),
            new(-25, 34), new(-17, 47), new(-4, 50), new(12, 46));
        Route(inlandDenBranch, den1, new Vector2(18, 32));
        Route(inlandDenBranch, eastLoop);
        Route(diaryBranch, upperEast, new(14, -29), new(2, -24), new(-6, -15));
        Route(upperEast, eastLoop, new(-6, 15), new(7, 20.5f), new(19, 23.5f), new(26, 28), new(31, 34));
        Route(upperEast, eastNearWall);
        int toInland = passages.Count;
        Route(entry, eastNearWall, new(23, -22), new(13, -21), new(9, -15));
        Route(eastLoop, eastSplit);
        Route(eastSplit, FarSide, new(36, 52), new(24, 62), new(10, 67));

        Route(eastSplit, den3, Ridge(56, 1, 12), Ridge(74, 1, 13), Ridge(83, 1, 14));
        Route(eastNearWall, eastLowerSplit, new(8, 4), new(10, 15), Ridge(17, 1, 3.3f),
            Ridge(28, 1, 2.6f), Ridge(43, 1, 3), Ridge(60, 1, 3.1f), Ridge(82, 1, 3.1f));
        Route(eastLowerSplit, den3);
        Route(eastLowerSplit, den5, Ridge(110, 1, 3.8f), Ridge(121, 1, 3.7f), Ridge(150, 1, 3.6f),
            Ridge(185, 1, 3.5f), Ridge(201, 1, 3.1f));
        Route(den3, den5, Ridge(112, 1, 13), Ridge(139, 1, 14), Ridge(174, 1, 13), Ridge(197, 1, 10));
        Route(den5, deadEnds[2]);
        CaveForks.Shape(nodes, passages, entry, toCampfire, toLowerValley, toInland, Campfire);
        Layout = new CaveLayout(nodes.ToArray(), passages.ToArray(), [Diary, FarSide, den1, den2, den3, den4, den5],
            Campfire);

        int Add(Vector2 ground) {
            nodes.Add(new Vector3(ground.X, Floor, ground.Y));
            return nodes.Count - 1;
        }
        int At(float along, float across) => Add(Terrain.Point(along, across));
        int AtPoint(Vector2 axes) => At(axes.X, axes.Y);
        int Survey(int side, float along, float offset) => AtPoint(Ridge(along, side, offset));
        void Route(int from, int to, params Vector2[] bends) => RouteAtHeight(from, to, CaveHeight.FullHeight, bends);
        void RouteAtHeight(int from, int to, CaveHeight height, params Vector2[] bends) {
            using var curve = new Curve2D { BakeInterval = .6f };
            curve.AddPoint(Ground(nodes[from]));
            for (int i = 0; i < bends.Length; i++) {
                var at = Terrain.Point(bends[i].X, bends[i].Y);
                var before = i == 0 ? Ground(nodes[from]) : Terrain.Point(bends[i - 1].X, bends[i - 1].Y);
                var after = i == bends.Length - 1 ? Ground(nodes[to]) : Terrain.Point(bends[i + 1].X, bends[i + 1].Y);
                var tangent = (after - before).Normalized() * (.24f * Math.Min(at.DistanceTo(before), at.DistanceTo(after)));
                curve.AddPoint(at, -tangent, tangent);
            }
            curve.AddPoint(Ground(nodes[to]));
            float length = curve.GetBakedLength();
            int count = Math.Max(1, Mathf.CeilToInt(length / SurveyStep));
            bool denFrom = Array.Exists(dens, den => den.Inside == from);
            bool denTo = Array.Exists(dens, den => den.Inside == to);
            int last = from;
            for (int i = 1; i <= count; i++) {
                int next = i == count ? to : Add(curve.SampleBaked(length * i / count));
                bool crawl = (denFrom && length * (i - 1) / count < CaveLayout.GrowlDistance)
                    || (denTo && length * (count - i) / count < CaveLayout.GrowlDistance);
                passages.Add(new(last, next, crawl ? CaveHeight.Crawling : height));
                last = next;
            }
        }
    }

    public static Vector2 Ground(Vector3 node) => new(node.X, node.Z);
    private static Vector2 Ridge(float along, int side, float depth) =>
        new(along, side * (Terrain.HalfWidth(along, side) + depth));
}
