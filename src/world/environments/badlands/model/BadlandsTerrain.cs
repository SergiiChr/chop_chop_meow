using System;
using System.Threading.Tasks;
using Godot;

namespace ChopChopMeow;

/// <summary>The rock and grassland on the other side of the valley caves.</summary>
public static class BadlandsTerrain {
    public const int HalfWidth = 96, Length = 160;
    internal const int Back = -56;
    private const int RegionBack = -1;
    private const int Row = 2 * HalfWidth + 1;

    /// <summary>A smooth zero-to-one transition between two measured edges.</summary>
    internal static float Transition(float from, float to, float value) {
        float t = Math.Clamp((value - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>The far mouth of the cave, and the way through it from daylight into rock.</summary>
    public static readonly Vector2 Mouth = Terrain.Point(9, 67), Inward = Vector2.Down;

    /// <summary>The world tiles enclosing the Badlands, with signed coordinates.</summary>
    public static readonly Rect2I Tiles = new(
        new Vector2I(Mathf.FloorToInt(Mouth.X - HalfWidth), Mathf.FloorToInt(Mouth.Y - Length)),
        new Vector2I(Row + 1, Length - RegionBack + 2));

    /// <summary>The place of a point measured across the Badlands and out from the cave mouth.</summary>
    public static Vector2 Point(float across, float outwards) => Mouth + new Vector2(across, -outwards);
    internal static Vector2 Local(Vector2 at) => new(at.X - Mouth.X, Mouth.Y - at.Y);

    /// <summary>Whether a point is inside the Badlands' footprint, including its cliffs.</summary>
    public static bool Contains(Vector2 at) {
        var p = Local(at);
        return Math.Abs(p.X) <= HalfWidth && p.Y is >= RegionBack and <= Length;
    }

    /// <summary>Whether someone can stand on the ground at this point.</summary>
    public static bool Open(Vector2 at) {
        var p = Local(at);
        if (!p.IsFinite() || Math.Abs(p.X) >= HalfWidth - 1 || p.Y is < 0 or >= Length - 1) return false;
        if (p.Y < 1 && Math.Abs(p.X) > 1) return false;
        var ground = At(p);
        return ground.Rock < 1.1f;
    }

    /// <summary>The height of the ground under this point in the Badlands.</summary>
    public static float Height(Vector2 at) => At(Local(at)).Height;

    internal readonly record struct Ground(float Height, float Rock) {
        public static Ground operator +(Ground a, Ground b) =>
            new(a.Height + b.Height, a.Rock + b.Rock);
        public static Ground operator *(Ground a, float scale) =>
            new(a.Height * scale, a.Rock * scale);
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

    private static float RockAt(Vector2 p, float breaking) {
        float side = HalfWidth - Math.Abs(p.X), end = Length - p.Y;
        float ridge = 12 + 4 * MathF.Sin(p.X * .071f + p.Y * .023f)
            + 3.5f * MathF.Sin(p.X * .17f - p.Y * .041f) + 2 * MathF.Sin(p.X * .31f + .7f);
        float rim = ridge * (1 - Transition(0, 15 + 3 * breaking, Math.Min(side, end)));
        float spread = Transition(3, 22, Math.Abs(p.X));
        float shoulder = .73f + .27f * MathF.Sin(p.X * .14f + 1.7f);
        float shoulderEdge = p.Y - spread * (6 + 2 * MathF.Sin(p.X * .093f));
        float back = 12 + 4 * MathF.Sin(p.X * .052f + .91f) + 1.3f * breaking;
        float bluff = back * (1 - Transition(-23, -1, shoulderEdge));
        bluff += 3.5f * shoulder * (1 - Transition(-8, 2, shoulderEdge));
        // A notch joins the opening in the arch. The wall fills in behind where the view changes to the cave.
        float throat = (1 - Transition(1.12f, 3.4f, Math.Abs(p.X))) * Transition(-6.5f, -2.1f, p.Y);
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
        float archBack = 4.5f * (1 - Transition(3.2f, 6.8f, Math.Abs(p.X)))
            * Transition(-8, -3, p.Y) * (1 - Transition(-2.2f, -.3f, p.Y));
        rim = Math.Max(rim, archBack);
        return rim;
    }

    private static Ground BuildGround(Vector2 p) {
        float apron = Transition(7, 18, p.Y) + Transition(8, 20, Math.Abs(p.X));
        float broad = MathF.Sin(p.X * .075f + p.Y * .051f) * MathF.Cos(p.Y * .048f - p.X * .033f);
        float broken = MathF.Sin(p.X * .63f + MathF.Sin(p.Y * .29f)) * MathF.Sin(p.Y * .64f - p.X * .15f);
        float dry = Math.Clamp(apron, 0, 1) * (.25f + .24f * broad + .06f * broken);
        float rock = RockAt(p, broken);
        return new Ground(dry + rock, rock);
    }

    private static class Survey {
        internal static readonly Ground[] Samples = Fill();

        private static Ground[] Fill() {
            var samples = new Ground[Row * (Length - Back + 1)];
            Parallel.For(Back, Length + 1, v => {
                for (int u = -HalfWidth; u <= HalfWidth; u++)
                    samples[(v - Back) * Row + u + HalfWidth] = BuildGround(new Vector2(u, v));
            });
            return samples;
        }
    }
}
