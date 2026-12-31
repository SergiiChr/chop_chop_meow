using System;
using System.Runtime.InteropServices;
using Godot;
using static ChopChopMeow.IndustrialCokeFurnaceShape;

namespace ChopChopMeow;

/// <summary>The level surface where the molten steel meets the inside of a tilting ladle.</summary>
internal sealed class LadlePool {
    private readonly ArrayMesh mesh = new();
    // A horizontal plane cuts each triangular face at most once.
    private readonly Vector3[] edge = new Vector3[Sides * 2];
    internal readonly MeshInstance3D Surface;
    internal ReadOnlySpan<Vector3> Edge => edge;
    private float lastSlope, lastLevel;

    internal LadlePool(Node3D ladle) {
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        int[] indices = new int[3 * (edge.Length - 2)];
        for (int i = 0; i < edge.Length - 2; i++) {
            indices[3 * i + 1] = i + 2;
            indices[3 * i + 2] = i + 1;
        }
        Cut(0, .10f);
        arrays[(int)Mesh.ArrayType.Vertex] = edge;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, flags: Mesh.ArrayFormat.FlagUseDynamicUpdate);
        Surface = ModelKit.Add(ladle, mesh, IndustrialCokeFurnaceProp.Molten, Vector3.Zero);
        Surface.CustomAabb = Ladle.GetAabb();
        Surface.Hide();
    }

    internal void Update(float fill, float tilt) {
        Surface.Visible = fill > 0;
        if (fill <= 0) return;
        float slope = Mathf.Tan(tilt);
        float level = Mathf.Min(Mathf.Lerp(FloorY, .10f, fill), Spout.Y - slope * Lip(0).Z);
        if (slope == lastSlope && level == lastLevel) return;
        Cut(slope, level);
        mesh.SurfaceUpdateVertexRegion(0, 0, MemoryMarshal.AsBytes(edge.AsSpan()));
    }

    private void Cut(float slope, float level) {
        lastSlope = slope;
        lastLevel = level;
        int count = 0;
        for (int i = 0; i < Sides; i++) {
            var a = Floor(i);
            var b = Floor(i + 1);
            var rim = Lip(i);
            // Follow the two triangles of the wall in order. Late in the pour the surface meets the floor too.
            Cross(a, rim);
            Cross(a, b);
            Cross(b, rim);
        }
        edge.AsSpan(count).Fill(count == 0 ? Vector3.Zero : edge[count - 1]);

        void Cross(Vector3 a, Vector3 b) {
            float start = a.Y - slope * a.Z - level, end = b.Y - slope * b.Z - level;
            if ((start < 0) != (end < 0)) edge[count++] = a.Lerp(b, start / (start - end));
        }
    }
}
