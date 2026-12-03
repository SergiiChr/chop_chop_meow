using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Builds the pale saltpeter seams set in cave walls, and caches one piece of it for piles and icons.</summary>
internal static class SaltpeterShape {
    internal static readonly StandardMaterial3D Material = ModelKit.Vertex(Surface.Flat, .79f);
    /// <summary>A seam's crusts stand so little out of the wall that the wall's own shadow would swallow them, so they take none.</summary>
    internal static readonly StandardMaterial3D InWall = Unshadowed();
    private static readonly Color Shadow = new("8b909f"), Side = new("bac0ca"), Top = new("f0eee2");
    /// <summary>Metres a crust's root lies behind the wall's face, and how far to either side of a deposit's place the face is looked for.</summary>
    private const float Sink = .22f, Probe = .7f;
    private static ArrayMesh? piece;

    private static StandardMaterial3D Unshadowed() {
        var material = (StandardMaterial3D)Material.Duplicate();
        material.DisableReceiveShadows = true;
        return material;
    }

    internal static ArrayMesh Piece => piece ??= BuildPiece();

    private static ArrayMesh BuildPiece() {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        Shelf(mesh, Transform3D.Identity, new Vector3(0, 0, -.018f), new Vector3(.223f, .137f, .155f), 51);
        Shelf(mesh, Transform3D.Identity, new Vector3(-.091f, .048f, .074f), new Vector3(.122f, .091f, .085f), 414);
        Shelf(mesh, Transform3D.Identity, new Vector3(.158f, .012f, .035f), new Vector3(.087f, .073f, .109f), 651);
        return mesh.Commit();
    }

    /// <summary>
    /// A deposit: a vein of crusts climbing a wall, each rooted behind the wall's face with its crown standing out of it.
    /// The wall rises from the model's origin and the rock lies toward +X. <paramref name="wall"/> gives how far toward
    /// the rock the face is at a point so far along the wall and so far up it, for the largest deposit's size.
    /// </summary>
    internal static ArrayMesh Seam(int seed, Func<float, float, float>? wall) {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        var random = new Random(seed * 7919 + 13);
        float phase = Next() * Mathf.Tau;
        const int crusts = 10, flecks = 6;
        for (int i = 0; i < crusts + flecks; i++) {
            bool fleck = i >= crusts;
            float climb = i / (crusts - 1f);
            float up = fleck ? .08f + .87f * Next() : .1f + .78f * climb + (Next() - .5f) * .08f;
            float along = fleck ? (Next() - .5f) * .9f : .26f * MathF.Sin(climb * 5.2f + phase) + (Next() - .5f) * .14f;
            float radius = fleck ? .05f + .04f * Next() : .11f + .1f * Next();
            float stands = radius * (.35f + .3f * Next());
            // A crust lies on the wall, leaning a little, and grows out of it toward the open passage.
            var lean = new Basis(Vector3.Up, (Next() - .5f) * .6f) * new Basis(Vector3.Back, (Next() - .5f) * .6f);
            var lies = lean * new Basis(Vector3.Up, Vector3.Left, Vector3.Back) * new Basis(Vector3.Up, Next() * Mathf.Tau);
            var root = new Vector3((wall?.Invoke(along, up) ?? 0) + Sink, up, along);
            Shelf(mesh, new Transform3D(lies, root), Vector3.Zero, new Vector3(radius, Sink + stands, radius * (.75f + .5f * Next())), random.Next());
        }
        return mesh.Commit();

        float Next() => (float)random.NextDouble();
    }

    /// <summary>
    /// How far toward the rock the drawn wall's face is from a deposit's place, at a point along the wall and up it, as
    /// <see cref="Seam"/> asks. Null for a deposit that is not in a cave.
    /// </summary>
    internal static Func<float, float, float>? Wall(Thing deposit) {
        if (deposit.CaveFloor is not float floor) return null;
        float size = Saltpeter.Size(deposit.Remaining);
        var into = Vector2.FromAngle(deposit.Rotation);
        var beside = new Vector2(-into.Y, into.X);
        return (along, up) => {
            var foot = deposit.Pos + beside * along * size;
            for (float toward = -Probe; toward <= Probe; toward += .02f) {
                var at = foot + into * toward;
                if (ValleyCaves.Map.Ground.Depth(new Vector3(at.X, floor + up * size, at.Y)) > 0) return toward / size;
            }
            return 0;
        };
    }

    /// <summary>A flat pale flake, with a chipped edge and layers exposed beneath the crown.</summary>
    private static void Shelf(SurfaceTool mesh, Transform3D lies, Vector3 root, Vector3 size, int seed) {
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
            Face(mesh, lies, a, b, d, outward, shade);
            Face(mesh, lies, b, c, d, outward, shade);
            Face(mesh, lies, d, c, e, outward, Side);
            Face(mesh, lies, c, f, e, outward, shade.Lightened(.16f));
            Face(mesh, lies, e, f, tip, Vector3.Up, Top.Lerp(Side, i % 4 * .105f));
            Face(mesh, lies, root, a, b, Vector3.Down, Shadow);
        }

        Vector3 At(int corner, float scale, float up) {
            var point = points[corner];
            return root + size * new Vector3(point.X * scale, up + point.Y * .34f * up, point.Z * scale);
        }
    }

    private static void Face(SurfaceTool mesh, Transform3D lies, Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Color tint) {
        (a, b, c, outward) = (lies * a, lies * b, lies * c, lies.Basis * outward);
        var normal = (c - a).Cross(b - a);
        if (normal.LengthSquared() < 1e-16f) return;
        normal = normal.Normalized();
        if (normal.Dot(outward) < 0) { (b, c) = (c, b); normal = -normal; }
        mesh.SetNormal(normal); mesh.SetColor(tint); mesh.AddVertex(a);
        mesh.SetNormal(normal); mesh.SetColor(tint); mesh.AddVertex(b);
        mesh.SetNormal(normal); mesh.SetColor(tint); mesh.AddVertex(c);
    }
}
