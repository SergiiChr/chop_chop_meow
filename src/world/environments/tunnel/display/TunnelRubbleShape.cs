using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Rounded cave boulders packed against the blocking face, and smaller stones heaped on the clear floor.</summary>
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

    internal static Mesh Heap(float from, float to, int seed, bool edge = false) {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        var random = new Random(3719 + seed);
        float depth = (from + to) * .5f;
        for (int layer = 0; layer < 4; layer++) {
            int columns = layer == 3 ? 3 : 4;
            for (int column = 0; column < columns; column++) {
                float side = (column - (columns - 1) * .5f) * .95f + Jitter(random, .28f);
                float height = .35f + layer * .78f + Jitter(random, .28f);
                float along = depth + Jitter(random, .52f) + (edge ? layer * .13f : 0);
                AddStone(mesh, WorldView.To3(TunnelTerrain.At(along, side), height),
                    new Vector3(.56f + .17f * random.NextSingle(), .60f + .14f * random.NextSingle(),
                        .48f + .21f * random.NextSingle()), random);
            }
        }
        for (int i = 0; i < 7; i++) {
            float size = .12f + .16f * random.NextSingle();
            float side = Jitter(random, 3.6f), along = depth + Jitter(random, .68f) - .25f;
            AddStone(mesh, WorldView.To3(TunnelTerrain.At(along, side), size * .45f), new Vector3(size, size * .8f, size), random);
        }
        return mesh.Commit();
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
