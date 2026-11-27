using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>A cutaway cave set for the cave review, with only the visible section of rock built.</summary>
internal static class CaveReviewSet {
    private const float Width = .87f;
    private static readonly StandardMaterial3D Rock = Vertex(Surface.Stone, .94f);
    private static readonly Color Floor = new("6a6053"), Wall = new("5c5149"), Lip = new("7e7160");

    public static void Tunnel(Node3D root, bool entrance, bool chamber, bool den = false) {
        var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        int rows = den ? 84 : 44;
        float from = entrance ? -3.8f : chamber ? -3 : 0, to = chamber ? 2.75f : den ? 12.6f : 10.5f;
        for (int row = 0; row < rows; row++) {
            float z = Mathf.Lerp(from, to, row / (float)rows), next = Mathf.Lerp(from, to, (row + 1f) / rows);
            float left = -HalfWidth(z, chamber, den), right = HalfWidth(z, chamber, den);
            float leftNext = -HalfWidth(next, chamber, den), rightNext = HalfWidth(next, chamber, den);
            for (int i = 0; i < 7; i++) {
                float u = i / 7f, v = (i + 1) / 7f;
                Quad(mesh, Ground(Mathf.Lerp(left - .07f, right + .07f, u), z, den), Ground(Mathf.Lerp(left - .07f, right + .07f, v), z, den),
                    Ground(Mathf.Lerp(leftNext - .07f, rightNext + .07f, v), next, den), Ground(Mathf.Lerp(leftNext - .07f, rightNext + .07f, u), next, den),
                    Vector3.Up, z < 0 && entrance ? new Color("756f4e") : Floor);
            }
            if (entrance && next <= -.04f) continue;
            float y = den ? DenHeight(z) : Headroom(Math.Max(z, 0), chamber);
            float yNext = den ? DenHeight(next) : Headroom(Math.Max(next, 0), chamber);
            for (int i = 0; i < 5; i++) {
                float lower = i / 5f, upper = (i + 1) / 5f;
                Quad(mesh, RockAt(left, lower * y, z, den), RockAt(left, upper * y, z, den),
                    RockAt(leftNext, upper * yNext, next, den), RockAt(leftNext, lower * yNext, next, den), Vector3.Right, Wall);
            }
            Quad(mesh, RockAt(left, y, z, den), RockAt(left * .47f, y - .10f, z, den),
                RockAt(leftNext * .47f, yNext - .10f, next, den), RockAt(leftNext, yNext, next, den), Vector3.Up, Lip);
            Quad(mesh, RockAt(left * .47f, y - .10f, z, den), RockAt(left * .47f, y + .20f, z, den),
                RockAt(leftNext * .47f, yNext + .20f, next, den), RockAt(leftNext * .47f, yNext - .10f, next, den), Vector3.Right, Lip);
            // The near wall is cut low so the player's hands remain visible from above.
            float edge = den ? .20f : .13f;
            Quad(mesh, RockAt(right, 0, z, den), RockAt(right, edge, z, den),
                RockAt(rightNext, edge, next, den), RockAt(rightNext, 0, next, den), Vector3.Left, Wall);
        }
        if (entrance) CaveMouthShape.AddTo(root, cutaway: true);
        if (chamber || den) EndWall(mesh, to, den);
        Add(root, mesh.Commit(), Rock, Vector3.Zero);
        LooseRock(root, from, to, chamber, den);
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
        var at = new Vector3(x, y, z);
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
                Quad(mesh, RockAt(x, y, z, den), RockAt(x + .306f, y, z, den),
                    RockAt(x + .306f, y + .39f, z, den), RockAt(x, y + .39f, z, den), Vector3.Forward, Wall);
            }
        }
    }

    private static void LooseRock(Node3D root, float from, float to, bool chamber, bool den) {
        var rock = Stone("635b4f");
        int count = den ? 57 : 29;
        for (int i = 0; i < count; i++) {
            float z = Mathf.Lerp(from + .18f, to - .15f, Thing.Variation(i, 59));
            float side = i % 3 == 0 ? 1 : -1;
            if (!den) {
                float x = side * (HalfWidth(z, chamber, false) - .05f - .25f * Thing.Variation(i, 62));
                float size = .034f + .112f * Thing.Variation(i, 64);
                Sphere(root, size, new Vector3(x, size * .12f, z), rock, new Vector3(1, .49f, 1.4f), 6);
                continue;
            }

            // Larger chips are lodged in the wall. Only low scree spreads toward the narrow track.
            bool lodged = i % 5 < 2;
            float offset = lodged ? .022f : -.055f - .042f * Thing.Variation(i, 62);
            float radius = lodged ? .074f + .098f * Thing.Variation(i, 64) : .028f + .066f * Thing.Variation(i, 64);
            float y = lodged ? radius * .52f + .16f * Thing.Variation(i, 57) : radius * .14f;
            var at = CaveDenPath.Bend(new Vector3(side * (CaveDenPath.HalfWidth(z) + offset), y, z));
            var chunk = Sphere(root, radius, at, rock, new Vector3(.75f, lodged ? .85f : .46f, 1.30f), 6);
            chunk.Rotation = new Vector3(.12f * Thing.Variation(i, 35), Mathf.Tau * Thing.Variation(i, 36),
                .12f * Thing.Variation(i, 38));
        }
    }

    private static void Quad(SurfaceTool mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outwards, Color color) {
        Face(a, b, c);
        Face(a, c, d);

        void Face(Vector3 p, Vector3 q, Vector3 r) {
            var normal = (r - p).Cross(q - p).Normalized();
            if (normal.Dot(outwards) < 0) { (q, r) = (r, q); normal = -normal; }
            bool floor = outwards == Vector3.Up && p.Y < .05f;
            mesh.SetNormal(floor ? Vector3.Up : normal);
            VertexAt(p); VertexAt(q); VertexAt(r);

            void VertexAt(Vector3 at) {
                float shade = .045f * Mathf.Sin(21 * at.X + 12 * at.Z + 14 * at.Y) +
                    .030f * Mathf.Cos(11 * at.X - 19 * at.Z);
                mesh.SetColor(shade < 0 ? color.Darkened(-shade) : color.Lightened(shade));
                mesh.AddVertex(at);
            }
        }
    }
}
