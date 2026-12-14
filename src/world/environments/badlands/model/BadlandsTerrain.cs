using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace ChopChopMeow;

/// <summary>The rock, grassland and connected waterways on the other side of the valley caves.</summary>
public static class BadlandsTerrain {
    public const int HalfWidth = 184, Length = 320;
    internal const int Back = -56;
    private const int RegionBack = -1;
    /// <summary>The height of the river's and the streams' surface.</summary>
    internal const float WaterLevel = -.13f;
    /// <summary>Metres of water a person can wade through, how far a bank slopes up from the water's edge, and how far green growth reaches from it.</summary>
    private const float WadeDepth = .48f, BankReach = 4, GreenReach = 11;
    /// <summary>Metres of water at the middle of the river, too deep to wade anywhere, and of a stream.</summary>
    private const float RiverDepth = 2.25f, StreamDepth = .82f;
    private const int Row = 2 * HalfWidth + 1;

    /// <summary>A smooth zero-to-one transition between two measured edges.</summary>
    internal static float Transition(float from, float to, float value) {
        float t = Math.Clamp((value - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>The Badlands' fixed map origin, at the settlement tunnel's portal.</summary>
    public static readonly Vector2 Origin = Terrain.Point(9, 67);
    /// <summary>The surface region, including the apron just behind the mouths.</summary>
    public static readonly Rect2 Footprint = new(Point(-HalfWidth, Length), new Vector2(2 * HalfWidth, Length - RegionBack));
    internal const float CaveAcross = -10;
    /// <summary>The original cave's opening and the way through it from daylight into rock.</summary>
    public static readonly Vector2 Mouth = Point(CaveAcross, 0), Inward = Vector2.Down;

    /// <summary>The place of a point measured across the Badlands and out from its southern edge.</summary>
    public static Vector2 Point(float across, float outwards) => Origin + new Vector2(across, -outwards);
    internal static Vector2 Local(Vector2 at) => new(at.X - Origin.X, Origin.Y - at.Y);

    /// <summary>A point straight out from the cave mouth into the Badlands.</summary>
    public static Vector2 OutsideCave(float distance) => Mouth - Inward * distance;

    /// <summary>Whether a point is inside the Badlands' footprint, including its cliffs and water.</summary>
    public static bool Contains(Vector2 at) {
        var p = Local(at);
        return Math.Abs(p.X) <= HalfWidth && p.Y is >= RegionBack and <= Length;
    }

    /// <summary>Whether someone can stand on the ground or in the shallows at this point.</summary>
    public static bool Open(Vector2 at) {
        var p = Local(at);
        if (!p.IsFinite() || Math.Abs(p.X) >= HalfWidth - 1 || p.Y is < 0 or >= Length - 1) return false;
        if (p.Y < 1 && Math.Abs(p.X - CaveAcross) > 1 && Math.Abs(p.X) > 1) return false;
        var ground = At(p);
        return ground.Rock < 1.1f && ground.Height >= WaterLevel - WadeDepth;
    }

    /// <summary>Whether the ground at this point lies under the river or a stream.</summary>
    public static bool InWater(Vector2 at) => Contains(at) && At(Local(at)).Height < WaterLevel;

    /// <summary>Whether a point lies on the green ground the water keeps.</summary>
    internal static bool Green(Vector2 at) => At(Local(at)).Verge > .45f;

    /// <summary>The height of the ground or water bed under this point in the Badlands.</summary>
    public static float Height(Vector2 at) => At(Local(at)).Height;

    /// <summary>The ground at a point: its height, how much rock stands there, how near the water's bank it is and how green the water keeps it.</summary>
    internal readonly record struct Ground(float Height, float Rock, float Bank, float Verge) {
        public static Ground operator +(Ground a, Ground b) =>
            new(a.Height + b.Height, a.Rock + b.Rock, a.Bank + b.Bank, a.Verge + b.Verge);
        public static Ground operator *(Ground a, float scale) =>
            new(a.Height * scale, a.Rock * scale, a.Bank * scale, a.Verge * scale);
    }

    /// <summary>A ground sample at a whole metre, shared by the mesh and the places feet can reach.</summary>
    internal static Ground Sample(int u, int v) => Survey.Samples[(v - Back) * Row + u + HalfWidth];

    private static Ground At(Vector2 p) {
        if (!p.IsFinite() || Math.Abs(p.X) > HalfWidth || p.Y is < Back or > Length) return default;
        int u = Math.Min((int)MathF.Floor(p.X), HalfWidth - 1);
        int v = Math.Min((int)MathF.Floor(p.Y), Length - 1);
        float x = p.X - u, z = p.Y - v;
        // The mesh cuts each square from its first corner to its opposite corner.
        var a = Sample(u, v);
        var d = Sample(u + 1, v + 1);
        return x >= z ? a * (1 - x) + Sample(u + 1, v) * (x - z) + d * z
            : a * (1 - z) + Sample(u, v + 1) * (z - x) + d * x;
    }

    private readonly record struct Mesa(Vector2 Centre, Vector2 Radii, float Height, float Turn, float Cut);
    private readonly record struct Reach(Vector2 A, Vector2 B, float WidthA, float WidthB, bool River);
    private readonly record struct Water(float Edge, float Bed);

    // The west tablelands, two narrow buttes by the river, the east escarpment and the broken north ridge.
    private static readonly Mesa[] Mesas = [
        new(new(-39, 6), new(29, 18), 12, .17f, .1f),
        new(new(31, 7), new(22, 18), 9, -.52f, .0f),
        new(new(-62, 49), new(21, 13), 6, .35f, .12f),
        new(new(54, 32), new(23, 12), 9, -.67f, .08f),
        new(new(-76, 130), new(37, 34), 23, .28f, .11f),
        new(new(-116, 150), new(27, 34), 18, -.34f, .17f),
        new(new(-125, 231), new(27, 50), 29, .42f, .19f),
        new(new(108, 143), new(42, 21), 26, .48f, .07f),
        new(new(130, 175), new(27, 36), 19, .14f, .11f),
        new(new(69, 181), new(18, 12), 9, -.48f, .04f),
        new(new(-15, 244), new(42, 27), 27, -.21f, .12f),
        new(new(33, 267), new(21, 32), 16, .51f, .1f),
        new(new(83, 289), new(40, 35), 24, -.48f, .18f),
        new(new(-74, 291), new(27, 25), 17, .38f, .1f)
    ];

    /// <summary>The river across the basin and the two streams that run down to it, as short straight reaches.</summary>
    private static Reach[] Channels() {
        var reaches = new List<Reach>();
        // Each knot is a point across and out from the mouth, and half the water's width there.
        Draw(true, [
            new(-194, 84, 4.5f), new(-153, 75, 4.9f), new(-110, 64, 4.2f), new(-55, 57, 4.4f),
            new(-20, 48, 5.3f), new(9, 42, 4.8f), new(47, 53, 4.7f), new(88, 69, 4.9f),
            new(127, 73, 6.2f), new(155, 84, 5.4f), new(194, 98, 5.3f)
        ]);
        Draw(false, [
            new(-171, 299, .4f), new(-152, 275, 1.4f), new(-159, 247, 1.7f), new(-156, 207, 1.9f),
            new(-147, 166, 1.6f), new(-150, 138, 2.0f), new(-130, 105, 1.6f), new(-121, 90, 2.3f),
            new(-102, 65, 2.5f)
        ]);
        Draw(false, [
            new(156, 310, .4f), new(156, 278, 1.5f), new(136, 244, 1.9f), new(153, 210, 2.4f),
            new(160, 180, 1.9f), new(156, 151, 2.7f), new(149, 129, 1.9f), new(120, 112, 2.4f),
            new(101, 91, 2.2f), new(102, 70, 2.8f)
        ]);
        return reaches.ToArray();

        void Draw(bool river, Vector3[] knots) {
            for (int i = 0; i + 1 < knots.Length; i++) {
                var a = knots[i];
                var b = knots[i + 1];
                var before = knots[Math.Max(i - 1, 0)];
                var after = knots[Math.Min(i + 2, knots.Length - 1)];
                var last = a;
                int steps = Mathf.CeilToInt(a.DistanceTo(b) / 5);
                for (int j = 1; j <= steps; j++) {
                    var next = a.CubicInterpolate(b, before, after, (float)j / steps);
                    reaches.Add(new Reach(new(last.X, last.Y), new(next.X, next.Y), last.Z, next.Z, river));
                    last = next;
                }
            }
        }
    }

    /// <summary>How far a point is from the nearest water's edge, and the bed or bank height the water gives it.</summary>
    private static Water WaterAt(Vector2 p, Reach[] reaches) {
        float edge = GreenReach, bed = float.PositiveInfinity;
        foreach (var reach in reaches) {
            float near = Math.Max(reach.WidthA, reach.WidthB) + GreenReach;
            if (p.X < Math.Min(reach.A.X, reach.B.X) - near || p.X > Math.Max(reach.A.X, reach.B.X) + near ||
                p.Y < Math.Min(reach.A.Y, reach.B.Y) - near || p.Y > Math.Max(reach.A.Y, reach.B.Y) + near) continue;
            var delta = reach.B - reach.A;
            float t = Math.Clamp((p - reach.A).Dot(delta) / delta.LengthSquared(), 0, 1);
            var centre = reach.A + delta * t;
            float width = Mathf.Lerp(reach.WidthA, reach.WidthB, t);
            float dist = p.DistanceTo(centre);
            float fromWater = dist - width;
            edge = Math.Min(edge, fromWater);
            if (fromWater > BankReach) continue;
            float depth = reach.River ? RiverDepth : StreamDepth;
            float floor = dist < width ? WaterLevel - depth * (1 - Mathf.Pow(dist / width, 1.55f))
                : WaterLevel + fromWater * .19f;
            bed = Math.Min(bed, floor);
        }
        return new Water(edge, bed);
    }

    private static float RockAt(Vector2 p, float breaking) {
        float side = HalfWidth - Math.Abs(p.X), end = Length - p.Y;
        float ridge = 12 + 4 * MathF.Sin(p.X * .071f + p.Y * .023f)
            + 3.5f * MathF.Sin(p.X * .17f - p.Y * .041f) + 2 * MathF.Sin(p.X * .31f + .7f);
        float rim = ridge * (1 - Transition(0, 15 + 3 * breaking, Math.Min(side, end)));
        float caveSide = Math.Abs(p.X - CaveAcross);
        float spread = Transition(3, 22, Math.Min(Math.Abs(p.X), caveSide));
        float shoulder = .73f + .27f * MathF.Sin(p.X * .14f + 1.7f);
        float shoulderEdge = p.Y - spread * (6 + 2 * MathF.Sin(p.X * .093f));
        float back = 12 + 4 * MathF.Sin(p.X * .052f + .91f) + 1.3f * breaking;
        float bluff = back * (1 - Transition(-23, -1, shoulderEdge));
        bluff += 3.5f * shoulder * (1 - Transition(-8, 2, shoulderEdge));
        // A notch joins the opening in the arch. The wall fills in behind where the view changes to the cave.
        float throat = (1 - Transition(1.12f, 3.4f, caveSide)) * Transition(-6.5f, -2.1f, p.Y);
        rim = Math.Max(rim, bluff * (1 - throat));
        foreach (var mesa in Mesas) {
            var offset = p - mesa.Centre;
            if (Math.Abs(offset.X) > mesa.Radii.Length() || Math.Abs(offset.Y) > mesa.Radii.Length()) continue;
            var local = offset.Rotated(mesa.Turn) / mesa.Radii;
            float angle = MathF.Atan2(local.Y, local.X);
            float edge = local.Length() + .075f * MathF.Sin(5 * angle + mesa.Turn * 8)
                + .045f * MathF.Sin(9 * angle) + .033f * breaking;
            float fan = 1 - Transition(.57f, 1, edge);
            float wall = 1 - Transition(.58f + mesa.Cut, .72f + mesa.Cut, edge);
            float bench = 1 - Transition(.78f, .84f, edge);
            float cap = 1 - Transition(.19f, .61f, edge);
            rim = Math.Max(rim, mesa.Height * (.13f * fan + .13f * bench + .65f * wall + .09f * cap));
        }
        // The low apron behind the arch keeps its roof, then rises below the ordinary camera's view.
        float entranceBack = Transition(32, 48, Math.Abs(p.X));
        float shoulderTop = 2.6f + Math.Max(0, -p.Y) * .1f;
        if (p.Y < 0) rim = Mathf.Lerp(Math.Min(rim, shoulderTop), rim, entranceBack);
        float archBack = 4.5f * (1 - Transition(3.2f, 6.8f, caveSide))
            * Transition(-8, -3, p.Y) * (1 - Transition(-2.2f, -.3f, p.Y));
        rim = Math.Max(rim, archBack);
        // The southern bluff continues over the excavated vault to the back of the portal.
        if (p.Y is > -24 and < 6 && Math.Abs(p.X) < 19) {
            var at = Point(p.X, p.Y);
            float depth = TunnelTerrain.Length - TunnelTerrain.Along(at);
            float sideRock = 1 - Transition(2.9f, 8.4f, Math.Abs(TunnelTerrain.Across(at)));
            float crest = 4.72f + .43f * breaking + .35f * MathF.Sin(p.X * .45f);
            float shoulderRock = crest * sideRock * Transition(-1.2f, .82f, depth) * (1 - Transition(12, 19, depth));
            rim = Math.Max(rim, shoulderRock);
        }
        return rim;
    }

    private static Ground BuildGround(Vector2 p, Reach[] reaches) {
        float apron = Transition(7, 18, p.Y) + Transition(8, 20, Math.Abs(p.X));
        float broad = MathF.Sin(p.X * .075f + p.Y * .051f) * MathF.Cos(p.Y * .048f - p.X * .033f);
        float broken = MathF.Sin(p.X * .63f + MathF.Sin(p.Y * .29f)) * MathF.Sin(p.Y * .64f - p.X * .15f);
        float dry = Math.Clamp(apron, 0, 1) * (.25f + .24f * broad + .06f * broken);
        float rock = RockAt(p, broken);
        var water = WaterAt(p, reaches);
        float bank = 1 - Transition(0, BankReach, water.Edge);
        float height = Mathf.Lerp(dry + rock * (1 - bank * .88f), Math.Min(water.Bed, .45f), bank);
        return new Ground(height, rock * (1 - bank), bank, 1 - Transition(1.8f, GreenReach, water.Edge));
    }

    private static class Survey {
        internal static readonly Ground[] Samples = Fill();

        private static Ground[] Fill() {
            var reaches = Channels();
            var samples = new Ground[Row * (Length - Back + 1)];
            Parallel.For(Back, Length + 1, v => {
                for (int u = -HalfWidth; u <= HalfWidth; u++)
                    samples[(v - Back) * Row + u + HalfWidth] = BuildGround(new Vector2(u, v), reaches);
            });
            return samples;
        }
    }
}
