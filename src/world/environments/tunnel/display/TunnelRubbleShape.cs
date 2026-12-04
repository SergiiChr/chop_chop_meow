using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The continuous sloping face of a rockfall, the boulders lodged in it, and the loose stone left on the clear floor.</summary>
internal static class TunnelRubbleShape {
    private const int Variants = 8;
    private static readonly Lazy<(Vector3[] Points, Vector3[] Normals)[]> Stones = new(() => {
        var stones = new (Vector3[], Vector3[])[Variants];
        for (int i = 0; i < stones.Length; i++) {
            var surface = NatureShape.RollingStone(i).SurfaceGetArrays(0);
            stones[i] = (surface[(int)Mesh.ArrayType.Vertex].AsVector3Array(), surface[(int)Mesh.ArrayType.Normal].AsVector3Array());
        }
        return stones;
    });
    private static readonly Color Stone = new("8e8576"), DarkStone = new("655d55");

    // The first chips sit at the edge of the walkable floor. The crown is farther into the blocked passage.
    internal const float Run = 3.9f;
    private const float Crown = TunnelTerrain.WideCeiling + .12f;

    internal static Mesh Collapse(int seed) {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        var random = new Random(3719 + seed);
        const int rows = 8, columns = 10;
        var points = new Vector3[rows + 1, columns + 1];
        for (int row = 0; row <= rows; row++)
            for (int col = 0; col <= columns; col++) {
                float u = col / (float)columns, v = row / (float)rows;
                if (col > 0 && col < columns) u += Jitter(random, .05f);
                if (row > 0 && row < rows) v += Jitter(random, .055f);
                float foot = Mathf.Lerp(-.12f, .09f, Mathf.SmoothStep(.78f, 1, Math.Abs(2 * u - 1)));
                float y = Mathf.Lerp(foot, Crown, v);
                float x = (2 * u - 1) * HalfWidth(y);
                points[row, col] = new Vector3(x, y, Slope(x, y));
            }
        for (int row = 0; row < rows; row++)
            for (int col = 0; col < columns; col++) {
                var a = points[row, col]; var b = points[row, col + 1];
                var c = points[row + 1, col + 1]; var d = points[row + 1, col];
                Facet(a, b, c); Facet(a, c, d);
            }

        // Seal the flanks where the overhead camera cuts away the near wall.
        for (int row = 0; row < rows; row++)
            for (int col = 0; col <= columns; col += columns) {
                var a = points[row, col]; var b = points[row + 1, col];
                var c = points[0, col] with { Z = b.Z }; var d = points[0, col] with { Z = a.Z };
                if (col == 0) {
                    Facet(a, b, c);
                    if (row > 0) Facet(a, c, d);
                } else {
                    Facet(c, b, a);
                    if (row > 0) Facet(d, c, a);
                }
            }

        // Scatter broken blocks at different depths in the bank. Low chips spill out between the larger blocks.
        const int blocks = 33;
        for (int i = 0; i < blocks; i++) {
            float rise = (i + random.NextSingle()) / blocks;
            float y = .08f + rise * 3.02f;
            float x = Jitter(random, 1.88f * HalfWidth(y));
            float radius = .13f + random.NextSingle() * .24f + rise * .22f;
            float depth = Slope(x, y) - radius * .24f;
            AddStone(mesh, new Vector3(x, y, depth), new Vector3(radius * (1.15f + random.NextSingle() * .65f),
                radius * (.65f + random.NextSingle() * .5f), radius), random);
        }
        return mesh.Commit();

        float Slope(float x, float y) => .12f + Run * Math.Max(y, 0) / Crown
            + .18f * CaveNoise.Ground(x * 2, y * 1.9f, seed) + .08f * Math.Abs(x);

        static float HalfWidth(float y) {
            float arch = Math.Max(0, (y - 1.47f) / (Crown - 1.47f));
            float width = TunnelTerrain.WideHalfWidth + .09f * Mathf.SmoothStep(.09f, .5f, y);
            return width * MathF.Sqrt(Math.Max(.04f, 1 - arch * arch));
        }

        void Facet(Vector3 a, Vector3 b, Vector3 c) {
            mesh.SetColor(DarkStone.Lerp(Stone, random.NextSingle() * .63f));
            mesh.SetNormal((c - a).Cross(b - a).Normalized());
            mesh.AddVertex(a); mesh.AddVertex(b); mesh.AddVertex(c);
        }
    }

    internal static Mesh LoosePile(int stones, int seed) {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        var random = new Random(7023 + seed);
        for (int i = 0; i < stones; i++) {
            float size = .105f + .085f * random.NextSingle();
            float angle = i * 2.4f + Jitter(random, .28f);
            float radius = i == 0 ? 0 : i < 9 ? .13f * Mathf.Sqrt(i) : .10f * Mathf.Sqrt(i - 8);
            float height = size * .60f + (i < 9 ? 0 : .11f);
            var at = new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
            AddStone(mesh, at, new Vector3(size, size * .80f, size * 1.15f), random);
        }
        return mesh.Commit();
    }

    private static float Jitter(Random random, float span) => (random.NextSingle() - .5f) * span;

    private static void AddStone(SurfaceTool mesh, Vector3 at, Vector3 size, Random random) {
        var (points, normals) = Stones.Value[random.Next(Variants)];
        var rotation = Basis.FromEuler(new Vector3(Jitter(random, .65f), random.NextSingle() * Mathf.Tau, Jitter(random, .65f)));
        var shape = rotation * Basis.FromScale(size);
        var normalBasis = shape.Inverse().Transposed();
        mesh.SetColor(Stone.Lerp(DarkStone, random.NextSingle()));
        for (int i = 0; i < points.Length; i++) {
            mesh.SetNormal((normalBasis * normals[i]).Normalized());
            mesh.AddVertex(at + shape * points[i]);
        }
    }
}
