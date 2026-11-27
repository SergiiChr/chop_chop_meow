using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>A cutaway cave set for the cave review, with only the visible section of rock built.</summary>
internal static class CaveReviewSet {
    private const float Width = .87f;
    private static readonly StandardMaterial3D CaveRock = Scanned(Scan.CaveRock, .94f);
    private static readonly StandardMaterial3D Outside = Vertex(Surface.Stone, .94f);
    private static readonly Color Floor = new("f2eee6"), Wall = new("e9e5de"), Lip = new("f5f2ed");
    private readonly record struct Point(Vector3 At, Vector2 Uv);

    public static void Tunnel(Node3D root, bool entrance, bool chamber, bool den = false) {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        mesh.SetMaterial(CaveRock);
        using var approach = new SurfaceTool();
        approach.Begin(Mesh.PrimitiveType.Triangles);
        approach.SetMaterial(Outside);
        int rows = den ? 84 : 60;
        float from = entrance ? -3.8f : chamber ? -3 : 0, to = chamber ? 2.75f : den ? 12.6f : 10.5f;
        int outsideRows = entrance ? Mathf.RoundToInt(rows * -from / (to - from)) : 0;
        for (int row = 0; row < rows; row++) {
            float z = Depth(row), next = Depth(row + 1);
            bool outside = row < outsideRows;
            float left = -HalfWidth(z, chamber, den), right = HalfWidth(z, chamber, den);
            float leftNext = -HalfWidth(next, chamber, den), rightNext = HalfWidth(next, chamber, den);
            for (int i = 0; i < 7; i++) {
                float u = i / 7f, v = (i + 1) / 7f;
                Quad(outside ? approach : mesh, FloorAt(left, right, u, z), FloorAt(left, right, v, z),
                    FloorAt(leftNext, rightNext, v, next), FloorAt(leftNext, rightNext, u, next),
                    Vector3.Up, outside ? new Color("756f4e") : Floor);
            }
            if (outside) continue;
            float y = den ? DenHeight(z) : Headroom(Math.Max(z, 0), chamber);
            float yNext = den ? DenHeight(next) : Headroom(Math.Max(next, 0), chamber);
            for (int i = 0; i < 5; i++) {
                float lower = i / 5f, upper = (i + 1) / 5f;
                Quad(mesh, WallAt(left, lower * y, z), WallAt(left, upper * y, z),
                    WallAt(leftNext, upper * yNext, next), WallAt(leftNext, lower * yNext, next), Vector3.Right, Wall);
            }
            Quad(mesh, WallAt(left, y, z), LipAt(left, y, z, 0),
                LipAt(leftNext, yNext, next, 0), WallAt(leftNext, yNext, next), Vector3.Up, Lip);
            Quad(mesh, LipAt(left, y, z, 0), LipAt(left, y, z, .30f),
                LipAt(leftNext, yNext, next, .30f), LipAt(leftNext, yNext, next, 0), Vector3.Right, Lip);
            // The near wall is cut low so the player's hands remain visible from above.
            float edge = den ? .20f : .13f;
            Quad(mesh, WallAt(right, 0, z), WallAt(right, edge, z),
                WallAt(rightNext, edge, next), WallAt(rightNext, 0, next), Vector3.Left, Wall);
        }
        if (chamber || den) EndWall(mesh, to, den);
        mesh.GenerateTangents();
        root.AddChild(new MeshInstance3D { Mesh = mesh.Commit() });
        if (entrance) {
            root.AddChild(new MeshInstance3D { Mesh = approach.Commit() });
            CaveMouthShape.AddTo(root, cutaway: true);
        }
        LooseRock(root, entrance ? 0 : from, to, chamber, den);
        FloorStones(root, entrance ? 0 : from, to, chamber, den);

        float Depth(int row) => !entrance ? Mathf.Lerp(from, to, row / (float)rows)
            : row < outsideRows ? Mathf.Lerp(from, 0, row / (float)outsideRows)
            : Mathf.Lerp(0, to, (row - outsideRows) / (float)(rows - outsideRows));

        Point FloorAt(float left, float right, float u, float z) {
            float x = Mathf.Lerp(left - .07f, right + .07f, u);
            return new(Ground(x, z, den), new(x, z));
        }

        // The scan follows distance around the section, across the floor and up each wall through to the ceiling.
        Point WallAt(float x, float y, float z) => new(RockAt(x, y, z, den), new(x + Mathf.Sign(x) * y, z));
        Point LipAt(float left, float y, float z, float lip) =>
            new(RockAt(left * .47f, y - .10f + lip, z, den), new(left * 1.53f - y - lip, z));
    }

    private static float DenHeight(float z) => 1.95f - 1.13f * Mathf.SmoothStep(.95f, CaveDenEncounter.CrawlStart, z)
        + .46f * Mathf.SmoothStep(CaveDenEncounter.Mouth, CaveDenPath.Chamber, z);

    public static float Headroom(float z, bool chamber = false) => chamber ? 1.95f :
        Mathf.Lerp(1.18f, 2.32f, Mathf.SmoothStep(2.08f, 2.96f, z)) -
        1.58f * Mathf.SmoothStep(5.85f, 6.63f, z);

    public static Vector3 DenWallGrip(float z, float y) =>
        RockAt(-CaveDenPath.HalfWidth(z), y, z, den: true) + Vector3.Right * .027f;

    private static float HalfWidth(float z, bool chamber, bool den) => den ? CaveDenPath.HalfWidth(z)
        : (chamber ? 1.45f : Width) + .07f * Mathf.Sin(z * 3)
            + (chamber ? 0 : .38f * Mathf.SmoothStep(2.1f, 3.14f, z) * (1 - Mathf.SmoothStep(5.75f, 6.64f, z)));

    private static Vector3 Ground(float x, float z, bool den) {
        float y = den ? .011f * Mathf.Sin(z * 14 + x * 11) * Mathf.SmoothStep(.10f, .37f, Mathf.Abs(x))
            : (Mathf.Abs(x) > .61f ? .032f : .009f) * Mathf.Sin(15 * z + 9 * x);
        float rough = .012f * Mathf.Sin(x * 26 - z * 16) * Mathf.Cos(z * 9 + x * 14);
        var at = new Vector3(x, y + rough, z);
        return den ? CaveDenPath.Bend(at) : at;
    }

    private static Vector3 RockAt(float x, float y, float z, bool den = false) {
        float face = den ? .023f * Mathf.Sin(z * 3.9f + y * 4.5f) + .012f * Mathf.Cos(z * 7.8f - y * 10)
            : .055f * Mathf.Sin(z * 8.1f + y * 11);
        var at = new Vector3(x + face, y <= .001f ? -.049f : y + .041f * Mathf.Cos(z * 7.3f + x * 10 + y), z);
        return den ? CaveDenPath.Bend(at) : at;
    }

    private static void EndWall(SurfaceTool mesh, float z, bool den) {
        for (int across = 0; across < 10; across++) {
            float x = -1.53f + across * .306f;
            for (int row = 0; row < 5; row++) {
                float y = row * .39f;
                Quad(mesh, EndAt(x, y), EndAt(x + .306f, y),
                    EndAt(x + .306f, y + .39f), EndAt(x, y + .39f), Vector3.Forward, Wall);
            }
        }

        Point EndAt(float x, float y) => new(RockAt(x, y, z, den), new(x, y));
    }

    private static void LooseRock(Node3D root, float from, float to, bool chamber, bool den) {
        int count = den ? 57 : 29;
        for (int i = 0; i < count; i++) {
            float z = Mathf.Lerp(from + .18f, to - .15f, Thing.Variation(i, 59));
            float side = i % 3 == 0 ? 1 : -1;
            if (!den) {
                float x = side * (HalfWidth(z, chamber, false) - .05f - .25f * Thing.Variation(i, 62));
                float size = .034f + .112f * Thing.Variation(i, 64);
                RockPiece(i, size, Ground(x, z, false), new(1, .49f, 1.4f));
                continue;
            }

            // Larger chips are lodged in the wall. Only low scree spreads toward the narrow track.
            bool lodged = i % 5 < 2;
            float offset = lodged ? .022f : -.055f - .042f * Thing.Variation(i, 62);
            float radius = lodged ? .074f + .098f * Thing.Variation(i, 64) : .028f + .066f * Thing.Variation(i, 64);
            float y = lodged ? radius * .52f + .16f * Thing.Variation(i, 57) : radius * .14f;
            var at = CaveDenPath.Bend(new Vector3(side * (CaveDenPath.HalfWidth(z) + offset), y, z));
            RockPiece(i, radius, at, new(.75f, lodged ? .85f : .46f, 1.30f));
        }

        void RockPiece(int i, float radius, Vector3 at, Vector3 shape) {
            var chunk = Add(root, NatureShape.Pebble(i % NatureShape.Variants, detail: 0), CaveRock, at,
                scale: shape * (radius / .30f));
            chunk.Rotation = new Vector3(.12f * Thing.Variation(i, 35), Mathf.Tau * Thing.Variation(i, 36),
                .12f * Thing.Variation(i, 38));
        }
    }

    private static void FloorStones(Node3D root, float from, float to, bool chamber, bool den) {
        int count = Mathf.CeilToInt((to - from) * 2.7f);
        for (int i = 0; i < count; i++) {
            float z = Mathf.Lerp(from + .25f, to - .25f, (i + Thing.Variation(i, 22)) / count);
            float across = HalfWidth(z, chamber, den);
            float side = i % 2 == 0 ? -1 : 1;
            // Flat clusters break up the floor without rising into the player's crawl track.
            float x = side * across * Mathf.Lerp(.32f, .74f, Thing.Variation(i, 24));
            float size = Mathf.Lerp(.30f, .56f, Thing.Variation(i, 27));
            var stones = Add(root, NatureShape.Lumps(i % NatureShape.Variants, detail: 0), CaveRock,
                Ground(x, z, den), scale: new Vector3(size, size * .31f, size));
            stones.Rotation = new Vector3(0, Mathf.Tau * Thing.Variation(i, 31), 0);
        }
    }

    private static void Quad(SurfaceTool mesh, Point a, Point b, Point c, Point d, Vector3 outwards, Color color) {
        Face(a, b, c);
        Face(a, c, d);

        void Face(Point p, Point q, Point r) {
            var normal = (r.At - p.At).Cross(q.At - p.At).Normalized();
            if (normal.Dot(outwards) < 0) { (q, r) = (r, q); normal = -normal; }
            mesh.SetNormal(normal);
            VertexAt(p); VertexAt(q); VertexAt(r);

            void VertexAt(Point point) {
                var at = point.At;
                float shade = .045f * Mathf.Sin(21 * at.X + 12 * at.Z + 14 * at.Y) +
                    .030f * Mathf.Cos(11 * at.X - 19 * at.Z);
                mesh.SetColor(shade < 0 ? color.Darkened(-shade) : color.Lightened(shade));
                mesh.SetUV(point.Uv);
                mesh.AddVertex(at);
            }
        }
    }
}
