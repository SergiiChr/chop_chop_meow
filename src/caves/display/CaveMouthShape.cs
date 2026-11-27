using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The X1 aperture cut through the cliff and the lining that continues behind it.</summary>
internal static class CaveMouthShape {
    private static readonly StandardMaterial3D Cliff = ModelKit.Vertex(Surface.Stone, .96f);
    private static readonly StandardMaterial3D CaveRock = ModelKit.Scanned(Scan.CaveRock, .94f);
    private static readonly Color Rim = new("605c53"), Inside = new("c7c4ba"), Deep = new("191916");
    private readonly record struct Point(Vector3 At, Vector2 Uv);
    // A shoulder of broken rock slopes up to the right, with steeper sides below it.
    private static readonly Vector2[] Outline = [
        new(-.80f, -.07f), new(-.78f, .19f), new(-.72f, .38f), new(-.75f, .56f),
        new(-.63f, .73f), new(-.60f, .89f), new(-.40f, .95f), new(-.32f, 1.09f),
        new(-.08f, 1.14f), new(.12f, 1.30f), new(.32f, 1.20f), new(.47f, 1.03f),
        new(.56f, .90f), new(.67f, .67f), new(.70f, .34f), new(.76f, -.07f),
    ];
    private static ArrayMesh? surface, section;

    public static ReadOnlySpan<Vector2> Opening => Outline;
    public static Vector2 Across => Terrain.Seaward;
    public static Vector2 Inward => -Terrain.Sideways;
    public static Mesh Mesh(bool cutaway) => cutaway ? section ??= Build(true) : surface ??= Build(false);
    public static void AddTo(Node3D root, bool cutaway) => root.AddChild(new MeshInstance3D { Mesh = Mesh(cutaway) });

    /// <summary>The path through the cliff at X1, where the staged valley view leaves out grass.</summary>
    public static bool FloorAt(Vector2 spot) {
        var local = ToLocal(spot);
        return Mathf.Abs(local.X) < 1.04f && local.Y is > -1.28f and < 3.3f;
    }

    /// <summary>The steep foot of the cliff comes forward to X1 and blends back into the range on either side.</summary>
    public static float CliffHeight(Vector2 spot, float height) {
        var local = ToLocal(spot);
        if (Mathf.Abs(local.X) >= 13 || local.Y is < -3 or >= 15) return height;
        float blend = (1 - Mathf.SmoothStep(4.5f, 13, Mathf.Abs(local.X))) * (1 - Mathf.SmoothStep(4, 15, local.Y));
        float toe = -.65f + .17f * local.X + .11f * Mathf.Sin(local.X * 1.84f);
        float depth = Mathf.Max(0, local.Y - toe);
        float cliff = depth * 1.42f + 1.95f * (1 - Mathf.Exp(-depth * 1.8f));
        return Mathf.Lerp(height, Mathf.Max(height, cliff), blend);
    }

    private static Vector2 ToLocal(Vector2 spot) {
        var from = spot - ValleyCaves.Entrance;
        return new(from.Dot(Across), from.Dot(Inward));
    }

    private static ArrayMesh Build(bool cutaway) {
        using var cliff = new SurfaceTool();
        cliff.Begin(Godot.Mesh.PrimitiveType.Triangles);
        cliff.SetMaterial(Cliff);
        using var lining = new SurfaceTool();
        lining.Begin(Godot.Mesh.PrimitiveType.Triangles);
        lining.SetMaterial(CaveRock);
        var lips = new Vector3[Outline.Length];
        var around = new float[Outline.Length];
        for (int i = 0; i < lips.Length; i++) {
            lips[i] = RimAt(Outline[i]);
            if (i > 0) around[i] = around[i - 1] + Outline[i - 1].DistanceTo(Outline[i]);
        }
        int last = cutaway ? 9 : Outline.Length - 1;
        for (int i = 0; i < last; i++) {
            int next = i + 1;
            var a = lips[i]; var b = lips[next];
            var edge = BrokenEdge(i); var edgeNext = BrokenEdge(next);
            var throat = ToDepth(i, .74f, .97f, -.035f);
            var throatNext = ToDepth(next, .74f, .97f, -.035f);
            var intoCave = new Vector3(-(a.X + b.X) * .5f, .47f - (a.Y + b.Y) * .5f, 0);
            float fracture = .075f + .07f * Mathf.Sin(i * 3.03f);
            Quad(cliff, FaceAt(a), FaceAt(edge), FaceAt(edgeNext), FaceAt(b), intoCave, Rim, fracture);
            Band(edge, throat, throatNext, edgeNext, .04f);
            if (cutaway) {
                var exposed = CutFace(a); var exposedNext = CutFace(b);
                Quad(cliff, FaceAt(a), FaceAt(b), FaceAt(exposedNext), FaceAt(exposed), Vector3.Forward, Rim, 0);
                Quad(cliff, FaceAt(exposed), FaceAt(exposedNext), FaceAt(exposedNext with { Z = .69f }),
                    FaceAt(exposed with { Z = .69f }), -intoCave, Rim, .06f);
                continue;
            }

            var middle = ToDepth(i, 1.55f, .93f, -.13f);
            var middleNext = ToDepth(next, 1.55f, .93f, -.13f);
            var end = ToDepth(i, 2.87f, .82f, -.33f);
            var endNext = ToDepth(next, 2.87f, .82f, -.33f);
            Band(throat, middle, middleNext, throatNext, .34f);
            Band(middle, end, endNext, middleNext, .72f);
            Triangle(lining, FaceAt(end), FaceAt(endNext), FaceAt(new(-.42f, .44f, 3.45f)), Vector3.Forward, Deep, 0);

            void Band(Vector3 start, Vector3 stop, Vector3 stopNext, Vector3 startNext, float shade) =>
                Quad(lining, Along(start, i), Along(stop, i), Along(stopNext, next), Along(startNext, next),
                    intoCave, Inside, shade);
        }
        if (!cutaway) AddFloor(cliff, lining);
        lining.GenerateTangents();
        return lining.Commit(cliff.Commit());

        Point Along(Vector3 at, int i) => new(at, new(around[i], at.Z));

        Vector3 BrokenEdge(int i) {
            var at = lips[i];
            var step = at.Lerp(ToDepth(i, .69f, .89f, -.035f), .30f + .13f * Mathf.Sin(i * 2.7f));
            return step with { Y = step.Y + (i is > 2 and < 13 ? .030f * Mathf.Cos(i * 1.71f) : 0) };
        }
    }

    private static void AddFloor(SurfaceTool cliff, SurfaceTool lining) {
        // The floor crosses the valley ground before it falls away, with no step or crack at the threshold.
        Vector3[] left = [new(-.85f, -.060f, -1.65f), new(-.85f, .019f, -.71f),
            new(-.92f, .016f, 1.54f), new(-1.02f, .042f, 2.87f)];
        Vector3[] right = [new(.81f, -.054f, -1.62f), new(.81f, .017f, -.81f),
            new(.66f, .017f, 1.54f), new(.34f, .040f, 2.87f)];
        float threshold = .24f;
        var leftInside = left[1].Lerp(left[2], threshold);
        var rightInside = right[1].Lerp(right[2], threshold);
        var ground = new Color("67583f");
        Floor(cliff, left[0], right[0], right[1], left[1], ground);
        Floor(cliff, left[1], right[1], rightInside, leftInside, ground);
        Floor(lining, leftInside, rightInside, right[2], left[2], Inside);
        Floor(lining, left[2], right[2], right[3], left[3], Inside);

        static Point FloorAt(Vector3 at) => new(at, new(at.X, at.Z));
        static void Floor(SurfaceTool mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tint) =>
            Quad(mesh, FloorAt(a), FloorAt(b), FloorAt(c), FloorAt(d), Vector3.Up, tint, 0, floor: true);
    }

    private static Vector3 RimAt(Vector2 point) {
        // Match the linear triangles of the terrain heightfield, and let the liner touch just past the cut edge.
        float front = -1.7f, back = .9f;
        for (int step = 0; step < 12; step++) {
            float depth = (front + back) * .5f;
            var at = ValleyCaves.Entrance + Across * point.X + Inward * depth;
            var corner = at.Floor();
            var uv = at - corner;
            float a = Height(corner), d = Height(corner + Vector2.One);
            float h = uv.X >= uv.Y
                ? a * (1 - uv.X) + Height(corner + Vector2.Right) * (uv.X - uv.Y) + d * uv.Y
                : a * (1 - uv.Y) + Height(corner + Vector2.Down) * (uv.Y - uv.X) + d * uv.X;
            if (h < Mathf.Max(.025f, point.Y)) front = depth;
            else back = depth;
        }
        return new(point.X, point.Y, front - .047f);

        static float Height(Vector2 spot) => CliffHeight(spot, Mathf.Max(0, MountainShape.Height(spot) - .03f));
    }

    private static Vector3 CutFace(Vector3 at) => new(at.X * 1.27f - .13f, at.Y * 1.38f, at.Z + .12f);
    private static Vector3 ToDepth(int i, float z, float scale, float bend) =>
        new(Outline[i].X * scale + bend, Outline[i].Y * scale, z);

    private static Point FaceAt(Vector3 at) => new(at, new(at.X, at.Y));

    private static void Quad(SurfaceTool mesh, Point a, Point b, Point c, Point d, Vector3 outwards, Color tint, float shade,
            bool floor = false) {
        Triangle(mesh, a, b, c, outwards, tint, shade, floor);
        Triangle(mesh, a, c, d, outwards, tint, shade, floor);
    }

    private static void Triangle(SurfaceTool mesh, Point a, Point b, Point c, Vector3 outwards, Color tint, float shade,
            bool floor = false) {
        var normal = (c.At - a.At).Cross(b.At - a.At).Normalized();
        if (normal.Dot(outwards) < 0) { (b, c) = (c, b); normal = -normal; }
        mesh.SetNormal(normal);
        Add(a); Add(b); Add(c);
        void Add(Point point) {
            var at = point.At;
            float grain = .08f * Mathf.Sin(at.X * 11 + at.Y * 17 + at.Z * 9);
            var color = floor ? tint.Lerp(Deep, Mathf.SmoothStep(-1.2f, 2.75f, at.Z)) : tint;
            mesh.SetColor(color.Darkened(shade).Lerp(shade > .20f ? Deep : new Color("8b806e"), .12f + grain));
            mesh.SetUV(point.Uv);
            mesh.AddVertex(at);
        }
    }
}
