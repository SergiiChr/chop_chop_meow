using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Cached mine portal and rock face, and the rock surfaces inside the passage.</summary>
internal static class MineShape {
    public const float FaceThickness = .65f, MouthHeight = 1.76f;
    private static ArrayMesh? outline, tunnel, portal, face;
    private static readonly Vector2[] MouthCorners = [
        new(-MinePassage.MouthHalfWidth, .02f), new(-MinePassage.MouthHalfWidth, .9f), new(-MinePassage.MouthHalfWidth, 1.66f),
        new(-.4f, MouthHeight), new(.4f, MouthHeight),
        new(MinePassage.MouthHalfWidth, 1.66f), new(MinePassage.MouthHalfWidth, .9f), new(MinePassage.MouthHalfWidth, .02f),
    ];
    internal static ReadOnlySpan<Vector2> MouthProfile => MouthCorners;
    public static Mesh Outline => outline ??= BuildOutline();
    public static Mesh Tunnel => tunnel ??= BuildTunnel();
    public static Mesh Portal => portal ??= BuildPortal();
    public static Mesh Face => face ??= BuildFace();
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

    /// <summary>The floor and two walls widen from the mouth before following the straight passage.</summary>
    public static Mesh Passage(float startWidth, float endWidth, float startHeight, float endHeight, bool roof, bool cut) {
        var s = Begin();
        float a = startWidth, b = endWidth;
        float heightA = cut ? .58f : startHeight, heightB = cut ? .58f : endHeight;
        if (roof) {
            Quad(s, new(-a, startHeight, 0), new(a, startHeight, 0), new(b, endHeight, -1), new(-b, endHeight, -1), Vector3.Down, "463f39");
            return s.Commit();
        }
        Quad(s, new(-a, .012f, 0), new(a, .012f, 0), new(b, .012f, -1), new(-b, .012f, -1), Vector3.Up, "746558");
        foreach (float side in new[] { -1f, 1f }) {
            var inward = new Vector3(-side, 0, 0);
            Quad(s, new(a * side, 0, 0), new(a * side, heightA, 0), new(b * side, heightB, -1), new(b * side, 0, -1), inward, side < 0 ? "57534b" : "65594d");
            if (cut) Quad(s, new(a * side, heightA, 0), new((a + .36f) * side, heightA, 0),
                new((b + .36f) * side, heightB, -1), new(b * side, heightB, -1), Vector3.Up, "615e53");
        }
        return s.Commit();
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

    private static ArrayMesh BuildFace() {
        const int cols = 6, rows = 4;
        var s = Begin();
        Vector3 Point(int x, int y) {
            float across = Mathf.Lerp(-MinePassage.HalfWidth, MinePassage.HalfWidth, (float)x / cols);
            float up = MinePassage.Ceiling * y / rows;
            bool edge = x is 0 or cols || y is 0 or rows;
            return new(across + (edge ? 0 : MathF.Sin(x * 9 + y * 4) * .12f), up, edge ? 0 : -.035f + MathF.Sin(x * 13 + y * 7) * .065f);
        }
        string[] shades = ["666057", "71655a", "776f62", "6e6658", "5f584f"];
        for (int y = 0; y < rows; y++)
            for (int x = 0; x < cols; x++) {
                Triangle(s, Point(x, y), Point(x + 1, y), Point(x + 1, y + 1), Vector3.Back, shades[(x * 7 + y * 3) % shades.Length]);
                Triangle(s, Point(x, y), Point(x + 1, y + 1), Point(x, y + 1), Vector3.Back, shades[(x * 3 + y * 7 + 1) % shades.Length]);
            }
        Vector3 Behind(Vector3 p) => p with { Z = -FaceThickness };
        // The cut reveals some rock beyond the front of the face, so it can be seen from above or from the side.
        for (int x = 0; x < cols; x++) {
            var a = Point(x, rows); var b = Point(x + 1, rows);
            Quad(s, a, b, Behind(b), Behind(a), Vector3.Up, shades[(x + 2) % shades.Length]);
        }
        foreach (int x in new[] { 0, cols }) {
            var low = Point(x, 0); var high = Point(x, rows);
            Quad(s, low, high, Behind(high), Behind(low), x == 0 ? Vector3.Left : Vector3.Right, "61594c");
        }
        Quad(s, Behind(Point(0, 0)), Behind(Point(cols, 0)), Behind(Point(cols, rows)), Behind(Point(0, rows)),
            Vector3.Forward, "5f584f");
        return s.Commit();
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

    private static void Quad(SurfaceTool s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, string tint) {
        Triangle(s, a, b, c, outward, tint); Triangle(s, a, c, d, outward, tint);
    }

    private static void Triangle(SurfaceTool s, Vector3 a, Vector3 b, Vector3 c, Vector3 outward, string tint) {
        var normal = (c - a).Cross(b - a).Normalized();
        if (normal.Dot(outward) < 0) { (b, c) = (c, b); normal = -normal; }
        s.SetColor(new Color(tint)); s.SetNormal(normal); s.AddVertex(a); s.AddVertex(b); s.AddVertex(c);
    }
}
