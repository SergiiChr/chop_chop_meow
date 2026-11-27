using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>A cutaway cave set for the cave review, with only the visible section of rock built.</summary>
internal static class CaveReviewSet {
    private const float Width = .87f;
    private static readonly StandardMaterial3D Rock = Vertex(Surface.Stone, .94f);
    private static readonly Color Floor = new("6a6053"), Wall = new("5c5149"), Lip = new("7e7160");

    public static void Tunnel(Node3D root, bool entrance, bool chamber) {
        var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        const int rows = 44;
        float from = entrance ? -3.8f : chamber ? -3 : 0, to = chamber ? 2.75f : 10.5f;
        for (int row = 0; row < rows; row++) {
            float z = Mathf.Lerp(from, to, row / (float)rows), next = Mathf.Lerp(from, to, (row + 1f) / rows);
            float left = -HalfWidth(z, chamber), right = HalfWidth(z, chamber);
            float leftNext = -HalfWidth(next, chamber), rightNext = HalfWidth(next, chamber);
            for (int i = 0; i < 7; i++) {
                float u = i / 7f, v = (i + 1) / 7f;
                Quad(mesh, Ground(Mathf.Lerp(left - .07f, right + .07f, u), z), Ground(Mathf.Lerp(left - .07f, right + .07f, v), z),
                    Ground(Mathf.Lerp(leftNext - .07f, rightNext + .07f, v), next), Ground(Mathf.Lerp(leftNext - .07f, rightNext + .07f, u), next),
                    Vector3.Up, z < 0 && entrance ? new Color("756f4e") : Floor);
            }
            if (entrance && next <= -.04f) continue;
            float y = Headroom(Math.Max(z, 0), chamber), yNext = Headroom(Math.Max(next, 0), chamber);
            for (int i = 0; i < 5; i++) {
                float lower = i / 5f, upper = (i + 1) / 5f;
                Quad(mesh, RockAt(left, lower * y, z), RockAt(left, upper * y, z),
                    RockAt(leftNext, upper * yNext, next), RockAt(leftNext, lower * yNext, next), Vector3.Right, Wall);
            }
            Quad(mesh, RockAt(left, y, z), RockAt(left * .47f, y - .10f, z),
                RockAt(leftNext * .47f, yNext - .10f, next), RockAt(leftNext, yNext, next), Vector3.Up, Lip);
            Quad(mesh, RockAt(left * .47f, y - .10f, z), RockAt(left * .47f, y + .20f, z),
                RockAt(leftNext * .47f, yNext + .20f, next), RockAt(leftNext * .47f, yNext - .10f, next), Vector3.Right, Lip);
            Quad(mesh, RockAt(right, 0, z), RockAt(right, .13f, z),
                RockAt(rightNext, .13f, next), RockAt(rightNext, 0, next), Vector3.Left, Wall);
        }
        if (entrance) Mouth(root);
        if (chamber) EndWall(mesh, to);
        Add(root, mesh.Commit(), Rock, Vector3.Zero);
        LooseRock(root, from, to, chamber);
    }

    public static float Headroom(float z, bool chamber = false) => chamber ? 1.95f :
        Mathf.Lerp(1.18f, 2.32f, Mathf.SmoothStep(2.08f, 2.96f, z)) -
        1.58f * Mathf.SmoothStep(5.85f, 6.63f, z);

    private static float HalfWidth(float z, bool chamber) => (chamber ? 1.45f : Width) + .07f * Mathf.Sin(z * 3) +
        (chamber ? 0 : .38f * Mathf.SmoothStep(2.1f, 3.14f, z) * (1 - Mathf.SmoothStep(5.75f, 6.64f, z)));
    private static Vector3 Ground(float x, float z) => new(x, (Mathf.Abs(x) > .61f ? .032f : .009f) * Mathf.Sin(15 * z + 9 * x), z);
    private static Vector3 RockAt(float x, float y, float z) =>
        new(x + .055f * Mathf.Sin(z * 8.1f + y * 11), y <= .001f ? -.049f : y + .041f * Mathf.Cos(z * 7.3f + x * 10 + y), z);

    private static void EndWall(SurfaceTool mesh, float z) {
        for (int across = 0; across < 10; across++) {
            float x = -1.53f + across * .306f;
            for (int row = 0; row < 5; row++) {
                float y = row * .39f;
                Quad(mesh, RockAt(x, y, z), RockAt(x + .306f, y, z),
                    RockAt(x + .306f, y + .39f, z), RockAt(x, y + .39f, z), Vector3.Forward, Wall);
            }
        }
    }

    public static void OverworldMouth(Node3D root) {
        var stone = Stone("6a6554");
        Mouth(root);
        // Side slabs carry the lintel back into the cliff. The dark recess closes the view behind it.
        Sphere(root, .61f, new Vector3(-.96f, .50f, 1.25f), stone, new Vector3(.78f, 1.32f, 1.74f), 9);
        Sphere(root, .62f, new Vector3(.99f, .48f, 1.32f), stone, new Vector3(.87f, 1.31f, 1.88f), 8);
        Sphere(root, .72f, new Vector3(-.18f, 1.31f, 1.26f), stone, new Vector3(1.76f, .66f, 1.67f), 8);
        Sphere(root, .67f, new Vector3(.07f, 1.11f, 2.21f), stone, new Vector3(1.70f, .88f, 1.46f), 10);
        Box(root, new Vector3(1.53f, 1.19f, .14f), new Vector3(0, .56f, 1.12f), Mat("151613", .96f));
    }

    private static void Mouth(Node3D root) {
        var stone = Stone("6a6554");
        Sphere(root, .5f, new Vector3(-.92f, .52f, -.025f), stone, new Vector3(.72f, 1.45f, .60f), 9);
        Sphere(root, .5f, new Vector3(.94f, .49f, -.04f), stone, new Vector3(.64f, 1.05f, .64f), 9);
        Sphere(root, .5f, new Vector3(-.51f, 1.41f, -.015f), stone, new Vector3(1.24f, .35f, .62f), 9);
        Sphere(root, .5f, new Vector3(.25f, 1.42f, -.015f), stone, new Vector3(1.4f, .38f, .58f), 8);
        Sphere(root, .5f, new Vector3(-1.21f, 1.27f, .25f), stone, new Vector3(.76f, 1.20f, 1.4f), 8);
    }

    private static void LooseRock(Node3D root, float from, float to, bool chamber) {
        var rock = Stone("635b4f");
        for (int i = 0; i < 29; i++) {
            float z = Mathf.Lerp(from + .18f, to - .15f, Thing.Variation(i, 59));
            float x = (i % 3 == 0 ? 1 : -1) * (HalfWidth(z, chamber) - .05f - .25f * Thing.Variation(i, 62));
            float size = .034f + .112f * Thing.Variation(i, 64);
            Sphere(root, size, new Vector3(x, size * .12f, z), rock, new Vector3(1, .49f, 1.4f), 6);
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
