using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace ChopChopMeow;

/// <summary>Draws the same ground triangles people stand on, and the water surface cut to where they dip under it.</summary>
internal static class BadlandsMesh {
    internal const int Side = 32;

    private sealed class Pieces(List<Vector3> vertices, List<Vector3> normals, List<Color>? paints, List<int> indices) {
        public Mesh Commit() {
            using var data = new Godot.Collections.Array();
            data.Resize((int)Mesh.ArrayType.Max);
            data[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
            data[(int)Mesh.ArrayType.Normal] = normals.ToArray();
            if (paints != null) data[(int)Mesh.ArrayType.Color] = paints.ToArray();
            // The lake's water material draws its whole surface where the shoreline coordinates are zero.
            else data[(int)Mesh.ArrayType.TexUV] = new Vector2[vertices.Count];
            data[(int)Mesh.ArrayType.Index] = indices.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, data);
            return mesh;
        }
    }

    internal readonly record struct Chunk(int Across, int Outwards, Mesh Ground, Mesh? Water);

    /// <summary>Builds metres of terrain into small squares so an ordinary game view draws only the parts nearby.</summary>
    internal static Chunk[] Build() {
        const int span = 2 * BadlandsTerrain.HalfWidth;
        const int length = BadlandsTerrain.Length - BadlandsTerrain.Back;
        const int columns = (span + Side - 1) / Side, rows = (length + Side - 1) / Side;
        var corners = new (int Across, int Outwards, Pieces Ground, Pieces? Water)[columns * rows];
        // Finish the shared survey before the workers start reading it.
        _ = BadlandsTerrain.Sample(-BadlandsTerrain.HalfWidth, BadlandsTerrain.Back);
        var spare = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, System.Environment.ProcessorCount - 2) };
        Parallel.For(0, corners.Length, spare, i => {
            int u = -BadlandsTerrain.HalfWidth + i % columns * Side, v = BadlandsTerrain.Back + i / columns * Side;
            var (ground, water) = Build(u, v, Math.Min(BadlandsTerrain.HalfWidth, u + Side), Math.Min(BadlandsTerrain.Length, v + Side));
            corners[i] = (u, v, ground, water);
        });
        var chunks = new Chunk[corners.Length];
        for (int i = 0; i < chunks.Length; i++) {
            var (u, v, ground, water) = corners[i];
            chunks[i] = new Chunk(u, v, ground.Commit(), water?.Commit());
        }
        return chunks;
    }

    private static (Pieces Ground, Pieces? Water) Build(int fromX, int fromZ, int toX, int toZ) {
        int row = toX - fromX + 1, count = row * (toZ - fromZ + 1);
        var ground = new List<Vector3>(count);
        var normals = new List<Vector3>(count);
        var paints = new List<Color>(count);
        var indices = new List<int>((toX - fromX) * (toZ - fromZ) * 6);
        var water = new List<Vector3>();
        var waterNormals = new List<Vector3>();
        var waterIndices = new List<int>();
        for (int v = fromZ; v <= toZ; v++)
            for (int u = fromX; u <= toX; u++) {
                var at = BadlandsTerrain.Sample(u, v);
                ground.Add(new Vector3(u - fromX, at.Height, fromZ - v));
                int left = Math.Max(-BadlandsTerrain.HalfWidth, u - 1), right = Math.Min(BadlandsTerrain.HalfWidth, u + 1);
                int near = Math.Max(BadlandsTerrain.Back, v - 1), far = Math.Min(BadlandsTerrain.Length, v + 1);
                float dx = (BadlandsTerrain.Sample(right, v).Height - BadlandsTerrain.Sample(left, v).Height) / (right - left);
                float dv = (BadlandsTerrain.Sample(u, far).Height - BadlandsTerrain.Sample(u, near).Height) / (far - near);
                normals.Add(new Vector3(-dx, 1, dv).Normalized());
                paints.Add(new Color(BadlandsTerrain.Transition(.32f, 3, at.Rock), at.Bank, GrassCover(u, v, at), at.Verge));
            }
        for (int v = fromZ; v < toZ; v++)
            for (int u = fromX; u < toX; u++) {
                int a = (v - fromZ) * row + u - fromX, d = a + row + 1;
                Triangle(a, d, a + 1);
                Triangle(a, a + row, d);
            }
        return (new Pieces(ground, normals, paints, indices), water.Count > 0 ? new Pieces(water, waterNormals, null, waterIndices) : null);

        void Triangle(int a, int b, int c) {
            indices.Add(a); indices.Add(b); indices.Add(c);
            const float level = BadlandsTerrain.WaterLevel;
            var first = ground[a]; var second = ground[b]; var third = ground[c];
            if (first.Y >= level && second.Y >= level && third.Y >= level) return;
            // The part of the triangle under the water's level is the water's surface over it.
            Span<Vector3> corners = [first, second, third];
            Span<Vector3> wet = stackalloc Vector3[4];
            int count = 0;
            for (int i = 0; i < corners.Length; i++) {
                var before = corners[(i + 2) % 3];
                bool under = corners[i].Y < level;
                if (under != before.Y < level) wet[count++] = before.Lerp(corners[i], (level - before.Y) / (corners[i].Y - before.Y));
                if (under) wet[count++] = corners[i];
            }
            int start = water.Count;
            for (int i = 0; i < count; i++) {
                water.Add(new Vector3(wet[i].X, level + .012f, wet[i].Z));
                waterNormals.Add(Vector3.Up);
            }
            for (int i = 1; i + 1 < count; i++) { waterIndices.Add(start); waterIndices.Add(start + i); waterIndices.Add(start + i + 1); }
        }
    }

    /// <summary>Irregular stands of bunchgrass and the open animal tracks and washes between them.</summary>
    internal static float GrassCover(float u, float v, BadlandsTerrain.Ground at) {
        if (v < 0) return 0;
        float stands = .51f + .23f * MathF.Sin(u * .22f + v * .096f) * MathF.Cos(v * .15f - u * .041f);
        stands += .17f * MathF.Sin(u * .059f - v * .19f) * MathF.Sin(v * .13f + u * .057f + 1.7f);
        stands += .11f * MathF.Cos(v * .49f + u * .47f) * MathF.Sin(u * .28f);
        float path = Math.Abs(u - 1.2f * MathF.Sin(v * .26f));
        float track = Mathf.Lerp(BadlandsTerrain.Transition(.72f, 2.1f, path), 1, BadlandsTerrain.Transition(12, 23, v));
        return Math.Clamp((stands + at.Verge * .32f) * track - at.Rock * .09f, 0, 1);
    }
}
