using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The folded Nettle fish net with its knotted mesh and the float that stays above water.</summary>
internal static class FishNetShape {
    private static TorusMesh? plainLoop;
    private static ArrayMesh? floatCork, floatBand, floatLashing;
    internal static readonly Vector3 FloatPick = new(0, .095f, 0);
    internal static readonly Vector3 FloatTie = new(0, .166f, 0);
    internal const float FloatPickLength = .16f;

    internal static Node3D Folded(bool detailed = true) {
        var root = new Node3D();
        var twine = Mat("b9a165", .9f);
        var knots = Mat("d3bc7f", .95f);
        // The net is doubled over its hanging loop. Crossed strands show the mesh even in the hotbar.
        var loop = new Vector3(0, -.047f, 0);
        if (detailed) Torus(root, .049f, .074f, loop, knots).RotationDegrees = Vector3.Right * 90;
        else Add(root, plainLoop ??= new TorusMesh { InnerRadius = .049f, OuterRadius = .074f, Rings = 10, RingSegments = 4 }, knots, loop, Vector3.Right * 90);
        int layers = detailed ? 2 : 1;
        int outerStrand = detailed ? 2 : 1;
        float spacing = detailed ? .047f : .087f;
        for (int layer = 0; layer < layers; layer++) {
            float z = .05f - layer * .10f;
            for (int strand = -outerStrand; strand <= outerStrand; strand++) {
                float x = strand * spacing;
                Tie(root, new(x * .52f, -.10f, z * .35f), new(x + .055f, -.43f, z), twine, .011f);
                Tie(root, new(x * .52f, -.10f, z * .35f), new(x - .055f, -.43f, z), knots, .009f);
            }
        }
        Tie(root, new(-.16f, -.43f, .01f), new(.16f, -.43f, .01f), twine, .023f);
        Cylinder(root, .058f, .058f, .12f, new(.075f, -.22f, .086f), Mat("c5643f", .75f), new(0, 0, -24), 8);
        Box(root, new(.123f, .033f, .025f), new(0, -.178f, .065f), knots, new(0, 0, 7));
        return root;
    }

    private static void Tie(Node3D root, Vector3 from, Vector3 to, Material material, float radius) {
        var strand = Cylinder(root, radius, radius, from.DistanceTo(to), (from + to) / 2, material, sides: 5);
        strand.Quaternion = new Quaternion(Vector3.Up, (to - from).Normalized());
    }

    internal static MeshInstance3D Float(Node3D root) {
        floatCork ??= FloatSurface(false);
        floatBand ??= FloatSurface(true);
        floatLashing ??= Lashing();
        Add(root, floatCork, Cork, Vector3.Zero);
        Add(root, floatLashing, Mat("ad8b5f", .98f), Vector3.Zero);
        return Add(root, floatBand, Filling, Vector3.Zero);
    }

    private static readonly StandardMaterial3D Cork = Vertex(Surface.Flat, .96f, tint: "bc905f");
    internal static Material Filling { get; } = Vertex(Surface.Flat, .89f, tint: "d77a42");
    internal static Material Ready { get; } = Vertex(Surface.Flat, .89f, tint: "84b949");

    private static ArrayMesh FloatSurface(bool band) {
        // A flattened cork blank with a hand-painted band between the rounded ends.
        ReadOnlySpan<Vector2> profile = [new(-.232f, 0), new(-.214f, .050f), new(-.162f, .104f), new(-.104f, .123f),
            new(.094f, .120f), new(.155f, .112f), new(.206f, .064f), new(.223f, 0)];
        const int sides = 10;
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 Point(Vector2 ring, int side) {
            var angle = Mathf.Tau * side / sides;
            float shape = 1 + .066f * Mathf.Sin(3 * angle + ring.X * 16);
            return new(ring.X, .054f + .78f * ring.Y * Mathf.Cos(angle) * shape, ring.Y * Mathf.Sin(angle) * shape);
        }

        for (int ring = 0; ring < profile.Length - 1; ring++) {
            if ((ring == 3) != band) continue;
            Vector2 from = profile[ring], to = profile[ring + 1];
            for (int side = 0; side < sides; side++) {
                var a = Point(from, side);
                var b = Point(to, side);
                var c = Point(to, side + 1);
                var d = Point(from, side + 1);
                var outward = ((a + b + c + d) * .25f - Vector3.Up * .054f) with { X = 0 };
                float tone = .83f + .04f * ((side * 7 + ring * 3) % 5);
                if (from.Y > 0) FloatFace(tool, a, b, d, outward, tone);
                if (to.Y > 0) FloatFace(tool, b, c, d, outward, tone);
            }
        }
        return tool.Commit();
    }

    private static ArrayMesh Lashing() {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        const int sides = 10;
        foreach (float x in (ReadOnlySpan<float>)[-.028f, .021f]) {
            for (int side = 0; side < sides; side++) {
                var from = Wrap(x, side);
                var to = Wrap(x, side + 1);
                var normal = (from + to) * .5f - new Vector3(x, .054f, 0);
                FloatFace(tool, from - Vector3.Right * .010f, from + Vector3.Right * .010f, to - Vector3.Right * .010f, normal, 1);
                FloatFace(tool, from + Vector3.Right * .010f, to + Vector3.Right * .010f, to - Vector3.Right * .010f, normal, 1);
            }
        }
        var knot = FloatTie + new Vector3(.035f, -.018f, .031f);
        FloatFace(tool, FloatTie + new Vector3(-.029f, -.018f, -.025f), knot,
            FloatTie + new Vector3(-.016f, .006f, .016f), Vector3.Up, 1);
        return tool.Commit();

        static Vector3 Wrap(float x, int side) {
            float angle = Mathf.Tau * side / sides;
            float wave = Mathf.Sin(angle * 3);
            return new(x + .007f * wave, .054f + .104f * Mathf.Cos(angle), .133f * Mathf.Sin(angle));
        }
    }

    private static void FloatFace(SurfaceTool tool, Vector3 a, Vector3 b, Vector3 c, Vector3 outward, float tone) {
        var normal = (c - a).Cross(b - a).Normalized();
        if (normal.Dot(outward) < 0) { (b, c) = (c, b); normal = -normal; }
        tool.SetColor(new Color(tone, tone, tone));
        tool.SetNormal(normal);
        tool.AddVertex(a); tool.AddVertex(b); tool.AddVertex(c);
    }
}
