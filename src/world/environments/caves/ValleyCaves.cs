using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The caves in the rock round the valley's inland end and behind both of its cliffs.
/// One entrance, X1, opens in the left cliff; every wolf den hangs off the passage behind it by a crawl.
/// </summary>
internal static class ValleyCaves {
    /// <summary>Metres a den's passage ends behind its mouth on the valley side.</summary>
    private const float BehindMouth = 2.5f;

    public static CaveMap Map { get; }
    /// <summary>The way in through X1: into the left cliff and a little up the valley, so the mouth turns toward the game's camera.</summary>
    public static readonly Vector2 Inward = (-Terrain.Sideways * .8f - Terrain.Seaward * .6f).Normalized();
    /// <summary>X1: the mouth, a hole at the foot of the left cliff.</summary>
    public static readonly Vector2 Entrance = Terrain.Point(32.3f, -Terrain.HalfWidth(32.3f, -1));
    /// <summary>Metres of the way in that keep their rock roof.</summary>
    private const float Roofed = 6;
    /// <summary>Metres of crawl that end at each den: long enough to hear its wolf before it comes out.</summary>
    private const float CrawlLength = 8;
    /// <summary>Metres of crawl in the middle of a passage that gates what lies beyond it.</summary>
    private const float GateLength = 6;
    /// <summary>The floor at X1, the way in from the valley.</summary>
    public static Vector3 Mouth { get; }
    /// <summary>The middle of the campfire room, X3.</summary>
    public static Vector3 Campfire { get; }
    private static readonly BatRoost[] batRoosts;
    public static ReadOnlySpan<BatRoost> BatRoosts => batRoosts;
    /// <summary>The end of the side passage where the skeleton lies with the diary, X2.</summary>
    public static Vector3 Diary { get; }
    /// <summary>The blocked end under the cliff on the far side of the range.</summary>
    public static Vector3 FarSide { get; }
    /// <summary>The way back along the passage from the skeleton's end, and from the blocked end.</summary>
    public static Vector2 DiaryBack { get; }
    public static Vector2 FarSideBack { get; }
    private static readonly Vector2[] deadEndBacks;
    /// <summary>The way back along the passage from each of the ends that lead nowhere.</summary>
    public static ReadOnlySpan<Vector2> DeadEndBacks => deadEndBacks;
    /// <summary>Where the pile lies with its crumpled page, on open ground a few steps from X1.</summary>
    public static readonly Vector2 Droppings = Terrain.Point(30.2f, -(Terrain.HalfWidth(32.3f, -1) - 1.3f));
    private static readonly Vector3[] deadEnds;
    /// <summary>The ends of the two side passages that lead nowhere.</summary>
    public static ReadOnlySpan<Vector3> DeadEnds => deadEnds;
    private static readonly int[] denEnds;
    /// <summary>For each wolf den, the place where its crawl ends behind the den's mouth.</summary>
    public static ReadOnlySpan<int> DenEnds => denEnds;
    private static readonly int[] denCrawls;
    /// <summary>For each wolf den, the crawl that ends at it.</summary>
    public static ReadOnlySpan<int> DenCrawls => denCrawls;

    static ValleyCaves() {
        var places = new List<Vector3>();
        var routes = new List<(int From, int To, CaveStance Stance, Vector3[] Line, float Roofed)>();
        var rooms = new List<(int From, int To, float FromWidth, float ToWidth, float Ceiling)>();

        // West of X1: the low way in, the campfire room and the passages round it.
        int x1 = Place(new Vector3(Entrance.X, 0, Entrance.Y));
        Mouth = places[x1];
        var inside = Entrance + Inward * 4;
        int a = Place(At(29, -29)), b = Place(At(34, -42));
        int roomLow = Place(At(30.5f, -63)), roomMiddle = Place(At(25.5f, -61.5f)), roomHigh = Place(At(21, -58));
        Campfire = places[roomMiddle];
        Route(x1, a, CaveStance.Bent, new Vector3(inside.X, 0, inside.Y), At(26.5f, -24));
        routes[^1] = routes[^1] with { Roofed = Roofed };
        // Between the two forks one can stand.
        Route(a, b, CaveStance.Standing, At(31.5f, -36));
        // The last stretch into the campfire room is a crawl, where a torch burns and a lantern is the light to carry.
        Route(b, roomLow, CaveStance.Crawling, At(33, -50), At(31.6f, -57));
        rooms.Add((roomLow, roomMiddle, 3.3f, 4.2f, 4.6f));
        rooms.Add((roomMiddle, roomHigh, 4.2f, 3, 4.6f));
        int sideEnd = Place(At(43.5f, -32));
        Gated(a, sideEnd, CaveStance.Bent, At(35, -31.5f));

        // From b a passage curls round and dips under the way to the room, then splits in two as far as the crawl to den 2.
        // It stays level until rock stands between it and the way to the room, so no ledge runs along the two.
        int k = Place(At(44.5f, -38.5f, -1.5f)), m = Place(At(59, -41, -.5f));
        Route(b, k, CaveStance.Bent, At(30, -42.5f), At(26.5f, -45, -.8f), At(25.5f, -49.5f, -2), At(28.5f, -53, -3),
            At(33, -54, -3), At(38, -52.5f, -2.8f), At(42, -47.5f, -2.2f), At(44, -42.5f, -1.8f));
        Route(k, m, CaveStance.Standing, At(49, -36.5f, -1.2f), At(54.5f, -37.5f, -.8f));
        // The second way leaves the fork eastward, wide of the passage that came up into it, so no long sliver of rock stands between them.
        Route(k, m, CaveStance.Bent, At(51, -44, -1.4f), At(54, -48, -1.2f), At(58.5f, -47.5f, -.8f));
        int den2 = DenEnd(1), den4 = DenEnd(3);
        DenCrawl(m, den2, At(57.5f, -35.5f, -.2f));

        // Behind the left cliff down to den 4.
        int left1 = Place(Left(98, 12)), left2 = Place(Left(124, 11)), left3 = Place(Left(156, 9));
        Route(m, left1, CaveStance.Standing, Left(70, 12), Left(84, 14));
        Gated(left1, left2, CaveStance.Bent, Left(112, 13));
        Route(left2, left3, CaveStance.Standing, Left(138, 13), Left(149, 11));
        DenCrawl(left3, den4, Left(161.5f, 6.5f));

        // North of the room: the skeleton's side passage and the way round the valley's inland end to den 1.
        int c = Place(At(8, -30)), d = Place(At(11.5f, 23.5f)), diary = Place(At(17.5f, -36.5f));
        Diary = places[diary];
        Route(roomHigh, c, CaveStance.Standing, At(13.5f, -52.5f), At(7.5f, -42));
        Gated(c, diary, CaveStance.Bent, At(12.5f, -34.5f));
        Route(c, d, CaveStance.Standing, At(2.5f, -17), At(0, -2), At(3, 12));
        int den1 = DenEnd(0), den3 = DenEnd(2), den5 = DenEnd(4);
        DenCrawl(d, den1, At(15.5f, 19.5f));

        // East of den 1: a short side passage, the outer way back west to the room and the way up to the far side.
        int e = Place(At(18.5f, 29.5f)), g = Place(At(26, 33)), f = Place(At(10.5f, 38.5f)), upperEnd = Place(At(4.5f, 46.5f));
        Route(d, e, CaveStance.Standing);
        Route(e, g, CaveStance.Standing);
        Route(e, f, CaveStance.Bent, At(16, 35.5f));
        Gated(f, upperEnd, CaveStance.Bent, At(8.5f, 43.5f));
        deadEnds = [places[sideEnd], places[upperEnd]];
        int outer1 = Place(At(-14, 2)), outer2 = Place(At(-14, -18)), h = Place(At(7, -70));
        Route(f, outer1, CaveStance.Standing, At(1, 33), At(-9, 20));
        Gated(outer1, outer2, CaveStance.Bent);
        Route(outer2, h, CaveStance.Standing, At(-10, -38), At(-3, -56));
        Gated(h, roomHigh, CaveStance.Bent, At(14, -65));
        Gated(h, roomLow, CaveStance.Standing, At(10, -80), At(20, -88), At(32, -86), At(38, -76), At(36, -68));
        var farMouth = BadlandsTerrain.Origin;
        int far = Place(new Vector3(farMouth.X, 0, farMouth.Y));
        FarSide = places[far];
        Gated(g, far, CaveStance.Standing, At(25, 44), At(19, 56));

        // Behind the right cliff down to dens 3 and 5.
        int right1 = Place(Right(56, 14)), right2 = Place(Right(72, 12)), n = Place(Right(89, 14));
        Route(g, right1, CaveStance.Standing, Right(40, 13));
        Gated(right1, right2, CaveStance.Bent);
        Route(right2, n, CaveStance.Standing);
        DenCrawl(n, den3, At(91.5f, Terrain.HalfWidth(91.5f, 1) + 8));
        int right3 = Place(Right(120, 12)), right4 = Place(Right(136, 14)), right5 = Place(Right(203, 9));
        Route(n, right3, CaveStance.Standing, Right(104, 13));
        Gated(right3, right4, CaveStance.Bent);
        Route(right4, right5, CaveStance.Standing, Right(152, 12), Right(168, 13), Right(184, 12), Right(196, 11));
        DenCrawl(right5, den5, Right(207.5f, 7.5f));

        denEnds = [den1, den2, den3, den4, den5];
        // Where passages meet, each opens up to the tallest of them.
        var sizes = new (float HalfWidth, float Ceiling)[places.Count];
        foreach (var route in routes) {
            var size = CaveTunnel.Size(route.Stance);
            foreach (int end in (ReadOnlySpan<int>)[route.From, route.To])
                if (size.Ceiling > sizes[end].Ceiling) sizes[end] = size;
        }
        var tunnels = new List<CaveTunnel>();
        denCrawls = new int[denEnds.Length];
        foreach (var route in routes) {
            int den = Array.IndexOf(denEnds, route.To);
            if (den >= 0) denCrawls[den] = tunnels.Count;
            tunnels.Add(new CaveTunnel(route.From, route.To, route.Stance, route.Line, sizes[route.From], sizes[route.To], 31 + tunnels.Count * 7, route.Roofed));
        }
        foreach (var room in rooms)
            tunnels.Add(new CaveTunnel(room.From, room.To, places[room.From], places[room.To], room.FromWidth, room.ToWidth, room.Ceiling));
        // The short end of the passage keeps its floor by the blockage.
        int recess = Place(Steppe(0, 1.6f));
        tunnels.Add(new CaveTunnel(far, recess, FarSide, places[recess], 1.05f, 1.05f, 2.5f));
        // Bend behind the bluff to the cave's own opening, away from the settlement tunnel.
        float opening = BadlandsTerrain.CaveAcross;
        int mouth = Place(Steppe(opening, 0));
        int turn = Place(Steppe(opening, -1.45f));
        Vector3[] exit = [FarSide, Steppe(-3, .65f), Steppe(-6.8f, .25f), places[turn]];
        var standing = CaveTunnel.Size(CaveStance.Standing);
        tunnels.Add(new CaveTunnel(far, turn, CaveStance.Standing, exit, standing, standing, 153));
        // The side passage opens into a broad turn that narrows to the mouth's straight throat.
        tunnels.Add(new CaveTunnel(turn, mouth, places[turn], places[mouth], standing.HalfWidth, 1.05f, 2.5f));
        // A short apron belongs to both floors so walking can cross the mouth in either direction.
        int farOutside = Place(Steppe(opening, 1.6f));
        tunnels.Add(new CaveTunnel(mouth, farOutside, places[mouth], places[farOutside], 1.05f, 1.05f, 2.5f));
        // The side passage opens into a high blind chamber beyond its crawl.
        int sideChamber = Place(At(2, 52));
        int sideWall = Place(At(1, 54));
        tunnels.Add(new CaveTunnel(upperEnd, sideChamber, places[upperEnd], places[sideChamber], 1.1f, 3.4f, 4.1f));
        tunnels.Add(new CaveTunnel(sideChamber, sideWall, places[sideChamber], places[sideWall], 3.4f, 1.4f, 4.1f));
        batRoosts = [new BatRoost(BatHabitats.Valley, roomMiddle, x1), new BatRoost(BatHabitats.Valley, sideChamber, x1)];
        Map = new CaveMap(places.ToArray(), tunnels.ToArray());
        DiaryBack = Back(diary);
        FarSideBack = Back(far);
        deadEndBacks = [Back(sideEnd), Back(upperEnd)];

        Vector2 Back(int end) {
            foreach (var tunnel in tunnels) {
                if (tunnel.To != end) continue;
                var bends = tunnel.Bends;
                return Ground(bends[Math.Max(0, bends.Length - 5)].Floor - bends[^1].Floor).Normalized();
            }
            throw new ArgumentException("No passage ends at this place.", nameof(end));
        }

        static Vector3 Steppe(float across, float outward) {
            var at = BadlandsTerrain.Point(across, outward);
            return new Vector3(at.X, 0, at.Y);
        }

        int Place(Vector3 at) { places.Add(at); return places.Count - 1; }
        int DenEnd(int den) {
            var mouth = WolfPatrols.Dens[den];
            var behind = mouth.Mouth - mouth.Face * BehindMouth;
            return Place(new Vector3(behind.X, 0, behind.Y));
        }
        void Route(int from, int to, CaveStance stance, params Vector3[] bends) {
            var line = new Vector3[bends.Length + 2];
            line[0] = places[from];
            bends.CopyTo(line, 1);
            line[^1] = places[to];
            routes.Add((from, to, stance, line, 0));
        }
        // A route with a crawl in its middle, which whoever goes on past it has to get through on hands and knees.
        void Gated(int from, int to, CaveStance stance, params Vector3[] bends) {
            var line = new Vector3[bends.Length + 2];
            line[0] = places[from];
            bends.CopyTo(line, 1);
            line[^1] = places[to];
            float length = 0;
            for (int i = 1; i < line.Length; i++) length += line[i - 1].DistanceTo(line[i]);
            float starts = (length - GateLength) / 2, ends = starts + GateLength, covered = 0;
            var before = new List<Vector3>(); var within = new List<Vector3>(); var after = new List<Vector3>();
            int low = -1, high = -1;
            for (int i = 1; i < line.Length; i++) {
                float piece = line[i - 1].DistanceTo(line[i]);
                if (low < 0 && covered + piece >= starts) low = Place(line[i - 1].Lerp(line[i], (starts - covered) / piece));
                if (high < 0 && covered + piece >= ends) high = Place(line[i - 1].Lerp(line[i], (ends - covered) / piece));
                covered += piece;
                if (i < line.Length - 1) (covered < starts ? before : covered < ends ? within : after).Add(line[i]);
            }
            Route(from, low, stance, before.ToArray());
            Route(low, high, CaveStance.Crawling, within.ToArray());
            Route(high, to, stance, after.ToArray());
        }
        // The last metres to a den are a crawl, and the way up to it from the passage is low.
        void DenCrawl(int from, int den, Vector3 bend) {
            Vector3 start = places[from], end = places[den];
            float last = bend.DistanceTo(end);
            if (last >= CrawlLength) {
                int low = Place(end.Lerp(bend, CrawlLength / last));
                Route(from, low, CaveStance.Bent, bend);
                Route(low, den, CaveStance.Crawling);
            } else {
                int low = Place(bend.Lerp(start, Math.Min(.8f, (CrawlLength - last) / bend.DistanceTo(start))));
                Route(from, low, CaveStance.Bent);
                Route(low, den, CaveStance.Crawling, bend);
            }
        }
    }

    public static Vector2 Ground(Vector3 at) => new(at.X, at.Z);

    /// <summary>
    /// How far the ground is let down to the valley's level in front of X1, from 0 to 1: a narrow worn way into the foot
    /// of the slope, so the ground runs level into the hole and nothing rises over its lower edge.
    /// </summary>
    public static float MouthWay(Vector2 p) {
        var offset = p - Entrance;
        float depth = offset.Dot(Inward), across = Math.Abs(offset.Dot(Inward.Orthogonal()));
        return Mathf.SmoothStep(MouthWayHalf + MouthWayEdge, MouthWayHalf, across) * Mathf.SmoothStep(-MouthWayOut - 1, -MouthWayOut, depth)
            * Mathf.SmoothStep(MouthWayIn + 1, MouthWayIn, depth);
    }

    /// <summary>Metres of the worn way's level floor to each side of X1's middle, over which its sides rise to the slope, and how far it reaches out in front of the hole and into it.</summary>
    private const float MouthWayHalf = 1.05f, MouthWayEdge = .5f, MouthWayOut = 1.5f, MouthWayIn = .3f;

    /// <summary>
    /// Where something <paramref name="reach"/> metres across rests on the drawn floor near a passage's end:
    /// <paramref name="along"/> metres back from the end and <paramref name="aside"/> to its side, or as far that way as
    /// the floor goes.
    /// It rests on the highest of the uneven floor under it, so none of it lies under the rock.
    /// </summary>
    public static Vector3 OnFloor(Vector3 end, Vector2 back, float along, float aside, float reach) {
        var from = Ground(end) + back * along;
        var offset = back.Orthogonal() * aside;
        var at = from;
        float floor = end.Y;
        for (float share = 1; share >= 0; share -= .25f)
            if (Map.Stand(from + offset * share, end.Y, out var spot)) { (at, floor) = (from + offset * share, spot.Floor); break; }
        float highest = floor;
        for (int i = 0; i < 16; i++) {
            var under = at + Vector2.FromAngle(i * Mathf.Tau / 8) * (i < 8 ? reach : reach / 2);
            if (Map.Spot(under, floor, out var spot)) highest = Math.Max(highest, Map.FloorAt(under, spot));
        }
        return new Vector3(at.X, highest + .015f, at.Y);
    }

    /// <summary>
    /// Where the drawn wall stands to one side of a floor point, <paramref name="up"/> metres over the floor, or false
    /// where no rock is met within <paramref name="reach"/> metres that way.
    /// </summary>
    public static bool Wall(Vector3 from, Vector2 aside, float up, float reach, out Vector2 at) {
        const float step = .03f;
        for (float outward = 0; outward <= reach; outward += step) {
            at = Ground(from) + aside * outward;
            if (Map.Ground.Depth(new Vector3(at.X, from.Y + up, at.Y)) > 0) return true;
        }
        at = Ground(from);
        return false;
    }

    /// <summary>A floor point by its distance along the valley and across it, and its height against the valley floor.</summary>
    private static Vector3 At(float along, float across, float height = 0) {
        var ground = Terrain.Point(along, across);
        return new Vector3(ground.X, height, ground.Y);
    }

    /// <summary>A floor point in the left range, <paramref name="depth"/> metres behind the cliff's foot.</summary>
    private static Vector3 Left(float along, float depth) => At(along, -(Terrain.HalfWidth(along, -1) + depth));
    private static Vector3 Right(float along, float depth) => At(along, Terrain.HalfWidth(along, 1) + depth);
}
