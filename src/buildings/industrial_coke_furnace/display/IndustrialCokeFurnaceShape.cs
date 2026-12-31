using Godot;

namespace ChopChopMeow;

/// <summary>Staggered masonry, a folded sheet hood with an offset flue and the ladle's cast shell and lining.</summary>
internal static class IndustrialCokeFurnaceShape {
    internal const float Height = 2.68f, FloorY = -.118f;
    internal const int Sides = 12;
    private const float FloorRadius = .128f, LipRadius = .274f, OuterRadius = .31f;
    internal static readonly Vector3 Vent = new(.436f, Height, -.59f);
    internal static readonly Vector3 Spout = new(0, .16f, .39f);
    internal static Vector3 Floor(int i) => Point(FloorRadius, FloorY, i);
    internal static Vector3 Lip(int i) => Point(LipRadius, Spout.Y, i, true);
    private static readonly NoiseTexture2D Wear = new() {
        Width = 256,
        Height = 256,
        Seamless = true,
        Noise = new FastNoiseLite { Seed = 79, Frequency = .054f, FractalOctaves = 5, FractalGain = .64f },
        ColorRamp = new Gradient {
            Offsets = [0, .22f, .31f, .39f, .61f, .8f, 1],
            Colors = [new("564c43"), new("937661"), new("b29f90"), new("c0bdba"), new("dedddd"), new("eae7df"), new("ffffff")]
        }
    };
    internal static readonly StandardMaterial3D Steel = Worn("ffffff");
    internal static readonly StandardMaterial3D Brick = ModelKit.Vertex(Surface.Stone, .96f);
    private static ArrayMesh? masonry, hood, ladle;
    internal static Mesh Masonry => masonry ??= BuildMasonry();
    internal static Mesh Hood => hood ??= BuildHood();
    internal static Mesh Ladle => ladle ??= BuildLadle();
    internal static readonly Mesh Puddle = BuildPuddle();

    private static Mesh BuildPuddle() {
        var s = new SurfaceTool();
        s.Begin(Mesh.PrimitiveType.Triangles);
        // A single low pool fans out from the impact, with a short edge against the bed.
        Vector3[] edge = [
            new(.49f, 0, 0), new(.38f, 0, .09f), new(.34f, 0, .163f), new(.09f, 0, .16f),
            new(-.047f, 0, .15f), new(-.071f, 0, .084f), new(-.164f, 0, .033f), new(-.125f, 0, -.105f),
            new(-.17f, 0, -.16f), new(-.04f, 0, -.266f), new(.029f, 0, -.238f), new(.12f, 0, -.327f),
            new(.24f, 0, -.225f), new(.32f, 0, -.237f), new(.33f, 0, -.122f), new(.43f, 0, -.11f)
        ];
        for (int i = 0; i < edge.Length; i++)
            Face(s, Vector3.Up * .043f, edge[i], edge[(i + 1) % edge.Length], Vector3.Up, i % 3 == 0 ? "b7adb0" : "e7dddc");
        return s.Commit();
    }

    internal static StandardMaterial3D Worn(string tint) {
        var material = ModelKit.Vertex(Surface.Metal, .78f, .39f, tint);
        material.AlbedoTexture = Wear;
        material.Uv1Triplanar = true;
        material.Uv1Scale = Vector3.One * 2.9f;
        return material;
    }

    private static ArrayMesh BuildMasonry() {
        var s = new SurfaceTool();
        s.Begin(Mesh.PrimitiveType.Triangles);
        // Only the brick faces show between the corner irons. The backing shows through the staggered joints.
        string[] shades = ["874c3b", "a7644c", "9f6250", "95543d", "824532", "976149", "ad7056"];
        for (int side = 0; side < 4; side++) {
            var normal = Vector3.Back.Rotated(Vector3.Up, side * Mathf.Pi / 2);
            var across = Vector3.Up.Cross(normal);
            int columns = side % 2 == 0 ? 5 : 4;
            float half = side % 2 == 0 ? .712f : .54f;
            var wall = new Vector3(0, 0, -.62f) + normal * (side % 2 == 0 ? .585f : .75f);
            Vector3 At(float x, float y) => wall + across * x + Vector3.Up * y;
            for (int row = 0; row < 11; row++) {
                float y = .181f + row * .123f;
                float width = half * 2 / columns;
                for (int i = 0; i <= columns; i++) {
                    float start = -half + width * (i - .5f * (row % 2));
                    float left = Mathf.Max(-half, start) + .004f, right = Mathf.Min(half, start + width) - .004f;
                    if (right <= left) continue;
                    // The full-width steel plate around the return opening covers these courses.
                    if (side == 0 && y >= .292f && y + .113f <= .632f) continue;
                    var tint = shades[(3 * row + i * 2 + side) % shades.Length];
                    Quad(s, At(left, y), At(left, y + .113f), At(right, y + .113f), At(right, y), normal, tint);
                }
            }
        }
        return s.Commit();
    }

    private static ArrayMesh BuildHood() {
        var s = new SurfaceTool();
        s.Begin(Mesh.PrimitiveType.Triangles);
        Vector3[] eaves = [new(-.795f, 1.565f, -1.24f), new(.795f, 1.565f, -1.24f), new(.795f, 1.565f, 0), new(-.795f, 1.565f, 0)];
        Vector3[] throat = [new(.245f, 1.88f, -.78f), new(.625f, 1.88f, -.78f), new(.625f, 1.88f, -.40f), new(.245f, 1.88f, -.40f)];
        for (int i = 0; i < 4; i++) {
            int j = (i + 1) % 4;
            var a = eaves[i];
            var b = eaves[j];
            var c = throat[j];
            var d = throat[i];
            var seam = (b - a).Normalized() * .025f;
            var up = Vector3.Up * .009f;
            Quad(s, a, b, c, d, Vector3.Up, "707478");
            Quad(s, a + up, a + up + seam, d + up + seam, d + up, Vector3.Up, "a79783");
            Quad(s, b + up - seam, b + up, c + up, c + up - seam, Vector3.Up, "908474");
            Quad(s, a + up, b + up, b.Lerp(c, .046f) + up, a.Lerp(d, .046f) + up, Vector3.Up, "928a7e");
        }
        Quad(s, throat[0], throat[1], throat[2], throat[3], Vector3.Up, "4e4d4b");
        // Two straps clamp the joints in the salvaged pipe. The last fold turns into the soot-lined bore.
        Turn(s, new Vector3(Vent.X, 0, Vent.Z), [
            (.157f, 1.871f, ""), (.157f, 1.974f, "68615b"), (.176f, 1.98f, "958272"),
            (.176f, 2.032f, "65564c"), (.152f, 2.037f, "b49c84"), (.152f, 2.40f, "585858"),
            (.17f, 2.404f, "866e59"), (.17f, 2.452f, "65564c"), (.15f, 2.46f, "b29e89"),
            (.15f, Height - .032f, "555458"), (.165f, Height, "826c59"), (.125f, Height, "b5a692"),
            (.125f, 2.49f, "211d1b"), (0, 2.49f, "110f10")
        ], 8);
        return s.Commit();
    }

    private static ArrayMesh BuildLadle() {
        var s = new SurfaceTool();
        s.Begin(Mesh.PrimitiveType.Triangles);
        Turn(s, Vector3.Zero, [
            (0, -.206f, ""), (.112f, -.206f, "393535"), (.211f, -.15f, "574f4b"),
            (.271f, -.058f, "665f58"), (.302f, .121f, "7c746b"), (OuterRadius, Spout.Y, "514d4b"),
            (LipRadius, Spout.Y, "b19e88"), (FloorRadius, FloorY, "937359"), (0, FloorY, "4f4039")
        ], Sides, spout: true);
        return s.Commit();
    }

    private static Vector3 Point(float radius, float y, int i, bool spout = false, int sides = Sides) {
        if (spout && i % sides == 0) {
            if (y == Spout.Y) return Spout - Vector3.Back * (OuterRadius - radius);
            if (y > 0) return new(0, y, Spout.Z - .021f);
        }
        float angle = i * Mathf.Tau / sides;
        return new Vector3(radius * Mathf.Sin(angle), y, radius * Mathf.Cos(angle));
    }

    private static void Turn(SurfaceTool s, Vector3 origin, (float Radius, float Y, string Tint)[] profile, int sides, bool spout = false) {
        Vector3 At(int ring, int i) => origin + Point(profile[ring].Radius, profile[ring].Y, i, spout, sides);
        for (int row = 1; row < profile.Length; row++) {
            var (r0, y0, _) = profile[row - 1];
            var (r1, y1, tint) = profile[row];
            for (int i = 0; i < sides; i++) {
                float angle = (i + .5f) * Mathf.Tau / sides;
                var outward = new Vector3(Mathf.Sin(angle) * (y1 - y0), r0 - r1, Mathf.Cos(angle) * (y1 - y0));
                var a = At(row - 1, i);
                var c = At(row, i + 1);
                if (r0 > 0) Face(s, a, At(row - 1, i + 1), c, outward, tint);
                if (r1 > 0) Face(s, a, c, At(row, i), outward, tint);
            }
        }
    }

    private static void Quad(SurfaceTool s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, string tint) {
        Face(s, a, b, c, outward, tint);
        Face(s, a, c, d, outward, tint);
    }

    private static void Face(SurfaceTool s, Vector3 a, Vector3 b, Vector3 c, Vector3 outward, string tint) {
        var normal = (c - a).Cross(b - a).Normalized();
        if (normal.Dot(outward) < 0) { (b, c) = (c, b); normal = -normal; }
        s.SetColor(new Color(tint));
        s.SetNormal(normal);
        s.AddVertex(a); s.AddVertex(b); s.AddVertex(c);
    }
}
