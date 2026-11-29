using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Caches the pale saltpeter crusts that grow on cave floors, and one piece of it for piles and icons.</summary>
internal static class SaltpeterShape {
    internal static readonly StandardMaterial3D Material = ModelKit.Vertex(Surface.Flat, .79f);
    private static readonly Color DarkRock = new("51433a"), RockTop = new("948175"),
        Shadow = new("8b909f"), Side = new("bac0ca"), Top = new("f0eee2");
    private static readonly ArrayMesh?[] Deposits = new ArrayMesh?[NatureShape.Variants];
    private static ArrayMesh? piece;

    internal static ArrayMesh Deposit(int variant) => Deposits[variant] ??= Build(variant, piece: false);
    internal static ArrayMesh Piece => piece ??= Build(0, piece: true);

    private static ArrayMesh Build(int variant, bool piece) {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        if (piece) {
            Shelf(mesh, new Vector3(0, 0, -.018f), new Vector3(.223f, .137f, .155f), 51);
            Shelf(mesh, new Vector3(-.091f, .048f, .074f), new Vector3(.122f, .091f, .085f), 414);
            Shelf(mesh, new Vector3(.158f, .012f, .035f), new Vector3(.087f, .073f, .109f), 651);
        } else {
            Rock(mesh, new Vector3(0, .127f, 0), new Vector3(.625f, .302f, .389f),
                513 + variant * 19, DarkRock, Shadow, RockTop);
            Shelf(mesh, new Vector3(-.075f, .27f, -.041f), new Vector3(.5f, .378f, .341f), 51 + variant * 71);
            Shelf(mesh, new Vector3(-.102f, .16f, .176f), new Vector3(.524f, .209f, .257f), 414 + variant * 29);
            Shelf(mesh, new Vector3(.324f, .058f, .047f), new Vector3(.298f, .231f, .312f), 651 + variant * 23);
            Shelf(mesh, new Vector3(-.435f, .016f, .26f), new Vector3(.205f, .125f, .153f), 251 + variant * 19);
            Shelf(mesh, new Vector3(.121f, .015f, .36f), new Vector3(.206f, .095f, .123f), 851 + variant * 17);
        }
        return mesh.Commit();
    }

    /// <summary>A flat pale flake, with a chipped edge and layers exposed beneath the crown.</summary>
    private static void Shelf(SurfaceTool mesh, Vector3 root, Vector3 size, int seed) {
        const int sides = 8;
        var random = new Random(seed);
        var points = new Vector3[sides];
        for (int i = 0; i < sides; i++) {
            float angle = (i + .35f * (float)random.NextDouble()) * MathF.Tau / sides;
            float reach = .76f + (float)random.NextDouble() * .24f;
            points[i] = new Vector3(MathF.Cos(angle) * reach, (float)random.NextDouble() - .5f,
                MathF.Sin(angle) * reach);
        }
        var tip = root + new Vector3(.09f * size.X, size.Y, -.17f * size.Z);
        for (int i = 0; i < sides; i++) {
            int j = (i + 1) % sides;
            var a = At(i, .76f, 0); var b = At(j, .76f, 0);
            var c = At(j, 1, .37f); var d = At(i, 1, .37f);
            var e = At(i, .88f, .72f); var f = At(j, .88f, .72f);
            var outward = (points[i] + points[j]) with { Y = 0 };
            var shade = Shadow.Lerp(Side, .24f + i % 3 * .14f);
            Face(mesh, a, b, d, outward, shade);
            Face(mesh, b, c, d, outward, shade);
            Face(mesh, d, c, e, outward, Side);
            Face(mesh, c, f, e, outward, shade.Lightened(.16f));
            Face(mesh, e, f, tip, Vector3.Up, Top.Lerp(Side, i % 4 * .105f));
            Face(mesh, root, a, b, Vector3.Down, Shadow);
        }

        Vector3 At(int corner, float scale, float up) {
            var point = points[corner];
            return root + size * new Vector3(point.X * scale, up + point.Y * .34f * up, point.Z * scale);
        }
    }

    private static void Rock(SurfaceTool mesh, Vector3 center, Vector3 size, int seed, Color dark, Color side,
        Color top) {
        var (points, triangles) = NatureShape.Shape(center, size, 1, seed, 6, .22f, .11f, -.015f, 3);
        for (int i = 0; i < triangles.Count; i += 3) {
            var a = points[triangles[i]]; var b = points[triangles[i + 1]]; var c = points[triangles[i + 2]];
            var from = (a + b + c) / 3 - center;
            float up = from.Normalized().Y;
            var tint = side.Lerp(dark, Mathf.SmoothStep(.16f, -.82f, up) * .7f)
                .Lerp(top, Mathf.SmoothStep(.02f, .72f, up) * (.42f + i % 7 * .07f));
            Face(mesh, a, b, c, from, tint);
        }
    }

    private static void Face(SurfaceTool mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Color tint) {
        var normal = (c - a).Cross(b - a);
        if (normal.LengthSquared() < 1e-16f) return;
        normal = normal.Normalized();
        if (normal.Dot(outward) < 0) { (b, c) = (c, b); normal = -normal; }
        mesh.SetNormal(normal); mesh.SetColor(tint); mesh.AddVertex(a);
        mesh.SetNormal(normal); mesh.SetColor(tint); mesh.AddVertex(b);
        mesh.SetNormal(normal); mesh.SetColor(tint); mesh.AddVertex(c);
    }
}
