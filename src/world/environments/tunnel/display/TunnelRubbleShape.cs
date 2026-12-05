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
    private const float Crown = TunnelTerrain.WideCeiling + .12f;

    internal static Mesh Collapse(int seed, int layers = TunnelProject.RubbleLayers, bool advancing = false) {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        var random = new Random(3719 + seed);
        float remaining = layers / (float)TunnelProject.RubbleLayers;
        float ridge = remaining * TunnelProject.RockfallRun;
        int rows = Mathf.CeilToInt(remaining * 8);
        const int columns = 10;
        var points = new Vector3[rows + 1, columns + 1];
        for (int row = 0; row <= rows; row++)
            for (int col = 0; col <= columns; col++) {
                float u = col / (float)columns, v = row / (float)rows;
                if (row < rows && col > 0 && col < columns) u += Jitter(random, .05f);
                if (row > 0 && row < rows) v += Jitter(random, .4f / rows);
                float foot = Mathf.Lerp(-.12f, .09f, Mathf.SmoothStep(.78f, 1, Math.Abs(2 * u - 1)));
                // The two exposed slopes share this uneven ridge. The arch opens above it as the top stones go.
                float high = remaining * Crown - 4 * remaining * (1 - remaining) * (.13f + .23f * Math.Abs(2 * u - 1));
                float y = Mathf.Lerp(foot, high, v);
                float x = (2 * u - 1) * HalfWidth(y);
                points[row, col] = new Vector3(x, y, Mathf.Lerp(Slope(x, y), ridge, v * v * v));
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
        // The valley toe retreats through successive bands of buried stone. Surviving blocks stay
        // at the same world position until the shovel reaches them or their layer is removed.
        const float bandDepth = .65f;
        float excavated = advancing ? 2 * (TunnelProject.RockfallRun - ridge) : 0;
        int firstBand = Mathf.FloorToInt(excavated / bandDepth);
        int lastBand = advancing && excavated > 0 ? firstBand + 1 : firstBand;
        for (int band = firstBand; band <= lastBand; band++) {
            float offset = band * bandDepth - excavated;
            const int blocks = 33;
            for (int i = 0; i < blocks; i++) {
                var block = new Random(seed * 37 + band * 1399 + i);
                float rise = (i + block.NextSingle()) / blocks;
                float y = .08f + rise * 3.02f;
                float x = Jitter(block, 1.88f * HalfWidth(y));
                float radius = .13f + block.NextSingle() * .24f + rise * .22f;
                if (layers < TunnelProject.RubbleLayers && y + radius * .45f > remaining * Crown) continue;
                float depth = Slope(x, y) + radius * .22f + offset;
                float v = Mathf.Clamp(y / (remaining * Crown), 0, 1);
                float exposedFace = Mathf.Lerp(Slope(x, y), ridge, v * v * v);
                if (depth < exposedFace - radius * .14f || depth > exposedFace + radius * 1.25f) continue;
                AddStone(mesh, new Vector3(x, y, depth), new Vector3(radius * (1.15f + block.NextSingle() * .65f),
                    radius * (.65f + block.NextSingle() * .5f), radius), block);
            }
        }
        return mesh.Commit();

        float Slope(float x, float y) => (TunnelProject.RockfallRun - .24f) * Math.Max(y, 0) / Crown
            + Mathf.SmoothStep(0, .65f, y) * (.18f * CaveNoise.Ground(x * 2, y * 1.9f, seed) + .08f * Math.Abs(x));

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
