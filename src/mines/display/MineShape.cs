using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Cached mine portal and rock face, and the rock surfaces inside the passage.</summary>
internal static class MineShape {
    public const float FaceThickness = .65f, MouthHeight = 1.76f;
    private static ArrayMesh? outline, tunnel, portal, passage, face, workingFace;
    private static readonly Vector2[] MouthCorners = [
        new(-MinePassage.MouthHalfWidth, .02f), new(-MinePassage.MouthHalfWidth, .9f), new(-MinePassage.MouthHalfWidth, 1.66f),
        new(-.4f, MouthHeight), new(.4f, MouthHeight),
        new(MinePassage.MouthHalfWidth, 1.66f), new(MinePassage.MouthHalfWidth, .9f), new(MinePassage.MouthHalfWidth, .02f),
    ];
    internal static ReadOnlySpan<Vector2> MouthProfile => MouthCorners;
    public static Mesh Outline => outline ??= BuildOutline();
    public static Mesh Tunnel => tunnel ??= BuildTunnel();
    public static Mesh Portal => portal ??= BuildPortal();
    public static Mesh Passage => passage ??= BuildPassage();
    public static Mesh Face => face ??= BuildFace(excavated: false);
    public static Mesh WorkingFace => workingFace ??= BuildFace(excavated: true);
    public static readonly StandardMaterial3D Timber = ModelKit.Vertex(Surface.Wood, .9f);
    public static readonly StandardMaterial3D Rock = ModelKit.Vertex(Surface.Stone, .98f);
    public static readonly StandardMaterial3D Unlit = new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };

    private static SurfaceTool Begin() { var s = new SurfaceTool(); s.Begin(Mesh.PrimitiveType.Triangles); return s; }
    private static string Shade(string tint, int step) => new Color(tint).Lerp(Colors.Black, MathF.Pow((step + 1) / 6f, .45f)).ToHtml(false);

    private static ArrayMesh BuildOutline() {
        var s = Begin(); const float portal = MineModel.PortalDepth;
        foreach (float x in new[] { -.8f, .8f }) Box(s, new(.06f, .03f, 3.3f), new(x, .02f, portal + 1.65f), "ffffff");
        foreach (float z in new[] { portal, portal + 3.3f }) Box(s, new(1.66f, .03f, .06f), new(0, .02f, z), "ffffff");
        foreach (float x in new[] { -.7f, .7f }) Box(s, new(.08f, 1.75f, .08f), new(x, .88f, portal), "ffffff");
        Box(s, new(1.56f, .08f, .08f), new(0, 1.75f, portal), "ffffff");
        return s.Commit();
    }

    private static ArrayMesh BuildTunnel() {
        var s = Begin();
        // Only the inward faces are needed; all outer faces lie inside the mountain outcrop.
        for (int i = 0; i < 6; i++) {
            float near = -i * MineModel.TunnelLength / 6, far = -(i + 1) * MineModel.TunnelLength / 6;
            Quad(s, new(-.75f, .02f, near), new(.75f, .02f, near), new(.75f, .02f, far), new(-.75f, .02f, far), Vector3.Up, Shade("3a332c", i));
            foreach (float x in new[] { -.72f, .72f })
                Quad(s, new(x, .02f, near), new(x, 1.78f, near), new(x, 1.78f, far), new(x, .02f, far), new(-x, 0, 0), Shade("3f3830", i));
            Quad(s, new(-.76f, 1.76f, near), new(.76f, 1.76f, near), new(.76f, 1.76f, far), new(-.76f, 1.76f, far), Vector3.Down, Shade("362f28", i));
        }
        Quad(s, new(-.75f, 0, -3), new(.75f, 0, -3), new(.75f, 1.8f, -3), new(-.75f, 1.8f, -3), Vector3.Back, "000000");
        return s.Commit();
    }

    /// <summary>Faceted rock around the floor, with its recesses measured from the mouth in metres.</summary>
    private static ArrayMesh BuildPassage() {
        using var mesh = Begin();
        const int throatSections = 3;
        const float maxDepth = MinePassage.StarterLength + MinePassage.AdvancePerStone * MinePassage.ExcavationLimit;
        int sections = Mathf.CeilToInt((maxDepth - MinePassage.ThroatLength) / .55f);
        float[] heights = [0, .24f, .49f, .75f, 1];
        float[] relief = [.11f, .31f, .47f, .38f, .24f];
        for (int i = 0; i < throatSections + sections; i++) {
            float from = Depth(i), to = Depth(i + 1);
            Quad(mesh, Wall(-1, 0, from), Wall(1, 0, from), Wall(1, 0, to), Wall(-1, 0, to), Vector3.Up, "ffffff", passage: true);
            for (int side = -1; side <= 1; side += 2) {
                for (int row = 0; row < heights.Length - 1; row++)
                    Quad(mesh, Wall(side, row, from), Wall(side, row + 1, from), Wall(side, row + 1, to), Wall(side, row, to),
                        new Vector3(-side, 0, 0), "ffffff", passage: true);
                Quad(mesh, Wall(side, heights.Length - 1, from), Crown(from), Crown(to), Wall(side, heights.Length - 1, to),
                    Vector3.Down, "ffffff", passage: true);
            }
        }
        return mesh.Commit();

        float Depth(int i) => i <= throatSections ? MinePassage.ThroatLength * i / throatSections
            : Mathf.Lerp(MinePassage.ThroatLength, maxDepth, (i - throatSections) / (float)sections);
        static float Roughness(float depth) => Mathf.SmoothStep(0, .9f, depth);
        static float Ceiling(float depth) => Mathf.Lerp(MouthHeight, MinePassage.Ceiling, Math.Min(1, depth / MinePassage.ThroatLength));
        Vector3 Wall(int side, int row, float depth) {
            int seed = side < 0 ? 31 : 73;
            float roughness = Roughness(depth);
            float broad = .5f + .5f * CaveNoise.Line(depth * .86f, seed);
            float facet = .5f + .5f * CaveNoise.Ground(depth * 1.6f, row * .72f, seed + 1);
            float width = MinePassage.WidthAt(depth) + roughness * relief[row] * (.22f + .47f * broad + .31f * facet);
            float height = .012f + (Ceiling(depth) - .012f) * heights[row];
            if (row > 0) height += roughness * (.16f * (facet - .5f) - (row == heights.Length - 1 ? .18f : 0));
            return new Vector3(side * width, height, -depth);
        }
        static Vector3 Crown(float depth) => new(0, Ceiling(depth) + Roughness(depth) * (.11f + .12f * CaveNoise.Line(depth * 1.2f, 93)), -depth);
    }

    /// <summary>The same rock opening, filled with the bright view from underground.</summary>
    internal static Mesh Daylight() {
        using var mesh = Begin();
        for (int i = 0; i < MouthCorners.Length; i++) {
            Add(MouthCorners[i], 0);
            Add(MouthCorners[(i + 1) % MouthCorners.Length], 0);
            Add(new Vector2(0, MouthHeight * .55f), 1);
        }
        return mesh.Commit();

        void Add(Vector2 at, float center) {
            mesh.SetUV(at);
            mesh.SetUV2(new Vector2(center, 0));
            mesh.AddVertex(new Vector3(at.X, at.Y, 0));
        }
    }

    private static ArrayMesh BuildFace(bool excavated) {
        const int cols = 6, rows = 4;
        using var s = Begin();
        Vector3 Point(int x, int y) {
            float across = 2f * x / cols - 1, height = y / (float)rows;
            float width = MinePassage.HalfWidth, ceiling = MinePassage.Ceiling;
            if (excavated) {
                // The rim overlaps the walls. Only the middle recedes behind the boulders.
                width += .14f + .26f * MathF.Sin(Mathf.Pi * height) + .10f * CaveNoise.Ground(x * .63f, y * .9f, 105);
                ceiling += .25f * CaveNoise.Line(x * .63f, 101) - .14f;
            }
            bool edge = x is 0 or cols || y is 0 or rows;
            float chip = edge ? 0 : (excavated ? -.275f : -.035f) + MathF.Sin(x * 13 + y * 7) * .065f;
            return new(across * width + (edge ? 0 : MathF.Sin(x * 9 + y * 4) * .12f), height * ceiling, chip);
        }
        string[] shades = ["666057", "71655a", "776f62", "6e6658", "5f584f"];
        for (int y = 0; y < rows; y++)
            for (int x = 0; x < cols; x++) {
                Triangle(s, Point(x, y), Point(x + 1, y), Point(x + 1, y + 1), Vector3.Back, shades[(x * 7 + y * 3) % shades.Length]);
                Triangle(s, Point(x, y), Point(x + 1, y + 1), Point(x, y + 1), Vector3.Back, shades[(x * 3 + y * 7 + 1) % shades.Length]);
                if (excavated)
                    Quad(s, Behind(Point(x, y)), Behind(Point(x + 1, y)), Behind(Point(x + 1, y + 1)), Behind(Point(x, y + 1)),
                        Vector3.Forward, "5f584f");
            }
        Vector3 Behind(Vector3 p) => p with {
            Z = excavated ? -FaceThickness + .125f * (1 + CaveNoise.Ground(p.X * 1.9f, p.Y * 1.9f, 113)) : -FaceThickness
        };
        // The cut reveals some rock beyond the front of the face, so it can be seen from above or from the side.
        for (int x = 0; x < cols; x++) {
            var a = Point(x, rows); var b = Point(x + 1, rows);
            Quad(s, a, b, Behind(b), Behind(a), Vector3.Up, shades[(x + 2) % shades.Length]);
        }
        int sideRows = excavated ? rows : 1;
        foreach (int x in new[] { 0, cols })
            for (int row = 0; row < sideRows; row++) {
                var low = Point(x, row * rows / sideRows); var high = Point(x, (row + 1) * rows / sideRows);
                Quad(s, low, high, Behind(high), Behind(low), x == 0 ? Vector3.Left : Vector3.Right, "61594c");
            }
        if (excavated) WorkingStones(s);
        else
            Quad(s, Behind(Point(0, 0)), Behind(Point(cols, 0)), Behind(Point(cols, rows)), Behind(Point(0, rows)),
                Vector3.Forward, "5f584f");
        return s.Commit();
    }

    /// <summary>Interlocking stones at the working face. Their front edges leave room for a miner to swing a pick.</summary>
    private static void WorkingStones(SurfaceTool mesh) {
        int seed = 731;
        void Stone(float x, float y, float front, float width, float height, float depth) {
            var (points, triangles) = NatureShape.Shape(Vector3.Zero, Vector3.One, 0, seed, 4, .22f, .09f, -2, 1);
            var turn = Basis.FromEuler(new Vector3(seed, seed * .4f, seed * .72f)).Scaled(new Vector3(width, height, depth));
            seed += 7;
            float tip = 0;
            for (int i = 0; i < points.Length; i++) {
                points[i] = turn * points[i];
                points[i].Y = Math.Max(points[i].Y, -y);
                tip = Math.Max(tip, points[i].Z);
            }
            AddStone(mesh, new Vector3(x, y, front - tip), points, triangles);
        }

        Stone(-1.04f, .39f, .15f, .72f, .69f, .52f);
        Stone(-.18f, .31f, .27f, .56f, .46f, .39f);
        Stone(.84f, .39f, .08f, .93f, .72f, .48f);
        Stone(-.66f, .21f, .33f, .34f, .32f, .32f);
        Stone(.38f, .18f, .32f, .36f, .28f, .29f);
        Stone(1.26f, .19f, .26f, .46f, .36f, .38f);

        Stone(-1.38f, 1.16f, .05f, .54f, .67f, .52f);
        Stone(-.58f, 1.03f, .13f, .69f, .52f, .46f);
        Stone(.14f, .85f, .01f, .47f, .44f, .4f);
        Stone(.63f, 1.3f, .17f, .6f, .56f, .52f);
        Stone(1.33f, 1.06f, -.02f, .62f, .46f, .5f);
        Stone(-.98f, .82f, .22f, .31f, .25f, .32f);
        Stone(.23f, 1.27f, .24f, .22f, .22f, .27f);

        Stone(-1.12f, 1.86f, .21f, .7f, .68f, .51f);
        Stone(-.18f, 1.79f, .06f, .67f, .61f, .55f);
        Stone(.31f, 2.18f, .23f, .48f, .44f, .5f);
        Stone(1.08f, 1.92f, .1f, .76f, .72f, .54f);
        Stone(-.62f, 2.18f, .29f, .35f, .37f, .36f);
        Stone(1.4f, 1.57f, .19f, .34f, .31f, .34f);
    }

    /// <summary>A broken piece of the roof with a few large fracture planes.</summary>
    internal static (Mesh Mesh, Vector3[] Points) Rubble(int variant) {
        using var mesh = Begin();
        var (points, triangles) = NatureShape.Shape(Vector3.Zero, Vector3.One, 0, 217 + variant * 7, 3, .24f, .12f, -2, 2);
        AddStone(mesh, Vector3.Zero, points, triangles);
        return (mesh.Commit(), points);
    }

    private static void AddStone(SurfaceTool mesh, Vector3 center, Vector3[] points, List<int> triangles) {
        for (int i = 0; i < triangles.Count; i += 3) {
            var a = points[triangles[i]];
            var b = points[triangles[i + 1]];
            var c = points[triangles[i + 2]];
            Triangle(mesh, center + a, center + b, center + c, a + b + c, "ffffff");
        }
    }

    private static ArrayMesh BuildPortal() {
        var s = Begin();
        foreach (float x in new[] { -.83f, .83f }) Bevel(s, new(.2f, 1.8f, .2f), new(x, .9f, .08f), .012f, "8a7a62");
        Bevel(s, new(1.96f, .22f, .26f), new(0, 1.89f, .08f), .015f, "8a7a62");
        foreach (int side in new[] { -1, 1 })
            Box(s, new(.1f, .42f, .12f), new(side * .55f, 1.65f, .08f), "796b57", new(0, 0, side * -45));
        // Each hood board meets the next on the same six-degree roof plane.
        for (int i = 0; i < 5; i++) {
            float z = .2f - i * .19f;
            Bevel(s, new(1.9f, .05f, .19f), new(0, 2.02f + z * .105f, z), .006f, i % 2 == 0 ? "6f6150" : "796b58", new(-6, 0, 0));
        }
        Box(s, new(.5f, .32f, .03f), new(-1.1f, 1.15f, .25f), "e8e2d2", new(0, 0, -3));
        Box(s, new(.4f, .06f, .031f), new(-1.1f, 1.22f, .25f), "b3261e", new(0, 0, -3));
        Box(s, new(.06f, .9f, .06f), new(-1.1f, .5f, .2f), "8a7a62");
        return s.Commit();
    }

    private static void Bevel(SurfaceTool s, Vector3 size, Vector3 center, float bevel, string tint, Vector3 rotation = default) {
        // Four-corner rings chamfer the horizontal edges without subdividing every vertical corner.
        var basis = Basis.FromEuler(rotation * (Mathf.Pi / 180));
        float x = size.X / 2, z = size.Z / 2, y = size.Y / 2;
        Vector3[] Ring(float width, float depth, float height) => new[] {
            center + basis * new Vector3(-width, height, -depth), center + basis * new Vector3(width, height, -depth),
            center + basis * new Vector3(width, height, depth), center + basis * new Vector3(-width, height, depth) };
        Vector3[][] rings = { Ring(x - bevel, z - bevel, -y), Ring(x, z, -y + bevel),
            Ring(x, z, y - bevel), Ring(x - bevel, z - bevel, y) };
        for (int row = 0; row < rings.Length - 1; row++)
            for (int i = 0; i < 4; i++) {
                int next = (i + 1) % 4;
                var outward = (rings[row][i] + rings[row][next]) / 2 - center; outward.Y = 0;
                Quad(s, rings[row][i], rings[row][next], rings[row + 1][next], rings[row + 1][i], outward, tint);
            }
        Quad(s, rings[0][0], rings[0][1], rings[0][2], rings[0][3], Vector3.Down, tint);
        Quad(s, rings[3][0], rings[3][1], rings[3][2], rings[3][3], Vector3.Up, tint);
    }

    private static void Box(SurfaceTool s, Vector3 size, Vector3 center, string tint, Vector3 rotation = default) {
        var basis = Basis.FromEuler(rotation * (Mathf.Pi / 180));
        foreach (var axis in new[] { Vector3.Right, Vector3.Left, Vector3.Up, Vector3.Down, Vector3.Back, Vector3.Forward }) {
            var u = axis.X != 0 ? Vector3.Up : Vector3.Right; var v = axis.Cross(u);
            Vector3 Corner(float x, float y) => center + basis * ((axis + u * x + v * y) * size / 2);
            Quad(s, Corner(-1, -1), Corner(1, -1), Corner(1, 1), Corner(-1, 1), basis * axis, tint);
        }
    }

    private static void Quad(SurfaceTool s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, string tint, bool passage = false) {
        Triangle(s, a, b, c, outward, tint, passage); Triangle(s, a, c, d, outward, tint, passage);
    }

    private static void Triangle(SurfaceTool s, Vector3 a, Vector3 b, Vector3 c, Vector3 outward, string tint, bool passage = false) {
        var normal = (c - a).Cross(b - a).Normalized();
        if (normal.Dot(outward) < 0) { (b, c) = (c, b); normal = -normal; }
        s.SetColor(new Color(tint)); s.SetNormal(normal);
        foreach (var point in (ReadOnlySpan<Vector3>)[a, b, c]) {
            if (passage) {
                int seed = point.X < 0 ? 47 : 53;
                float edge = 1.08f + .49f * CaveNoise.Line(-point.Z * 1.04f, seed) + .19f * CaveNoise.Line(-point.Z * 2.25f, seed + 1);
                s.SetUV2(new Vector2(edge, 0));
            }
            s.AddVertex(point);
        }
    }
}
