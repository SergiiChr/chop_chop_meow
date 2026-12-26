using System;
using System.Runtime.InteropServices;
using Godot;

namespace ChopChopMeow;

/// <summary>A fine diamond mesh whose weighted edge carries the cast and draws the slack strands after it.</summary>
internal sealed class FishNetMesh {
    private const int Sectors = 18, Rings = 5;
    private const float OpenRadius = 1.56f;
    internal const int ContactPoints = 6;
    private readonly record struct Strand(int From, int To);
    private readonly Strand[] twine = new Strand[Sectors * (2 * Rings - 1)];
    private readonly Strand[] rim = new Strand[Sectors];
    private readonly Vector3[] knots = new Vector3[1 + Rings * Sectors];
    private readonly Vector3[] twineVertices = new Vector3[Sectors * (2 * Rings - 1) * 8];
    private readonly Vector3[] rimVertices = new Vector3[Sectors * 8];
    private readonly ArrayMesh cloth = new();
    private static readonly Vector2[] directions = MakeDirections();
    internal Node3D Root { get; } = new();

    internal FishNetMesh() {
        int next = 0;
        for (int sector = 0; sector < Sectors; sector++) {
            twine[next++] = new(0, Knot(0, sector));
            for (int ring = 0; ring < Rings - 1; ring++) {
                int inner = Knot(ring, sector);
                twine[next++] = new(inner, Knot(ring + 1, sector));
                twine[next++] = new(inner, Knot(ring + 1, sector + (ring % 2 == 0 ? -1 : 1)));
            }
            rim[sector] = new(Knot(Rings - 1, sector), Knot(Rings - 1, sector + 1));
        }

        AddSurface(twineVertices, Fiber);
        AddSurface(rimVertices, WeightedRim);
        Root.AddChild(new MeshInstance3D {
            Mesh = cloth,
            CustomAabb = new Aabb(-Vector3.One * 2.4f, Vector3.One * 4.8f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        Cast(.68f, OpenRadius);
    }

    private static readonly StandardMaterial3D Fiber = Thread(new Color("e0caa3"), .26f);
    private static readonly StandardMaterial3D WeightedRim = Thread(new Color("b49767"), .24f);

    private static StandardMaterial3D Thread(Color color, float bounce) => new() {
        AlbedoColor = color,
        Roughness = .97f,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        EmissionEnabled = true,
        Emission = color,
        EmissionEnergyMultiplier = bounce
    };

    /// <summary>Preserves the rim's release momentum and lets different parts of the cloth follow at different speeds.</summary>
    internal void Cast(float progress, float radius, Vector3? heldRim = null, float heldWidth = 0, Vector3 rimMomentum = default) {
        float settling = Mathf.SmoothStep(.77f, 1, progress);
        float carry = progress * (1 - progress) * (1 - progress);
        for (int index = 0; index < directions.Length; index++) {
            var direction = directions[index];
            float distance = (index / Sectors + 1f) / Rings;
            float trailing = .5f - .5f * direction.Y;
            float uneven = Mathf.Sin(index % Sectors * Mathf.Tau / Sectors * 3 + .5f);
            float lag = .23f * trailing + .09f * (1 - distance) + .04f * uneven;
            float open = Mathf.SmoothStep(.02f + lag, .63f + lag, progress);
            float bow = Mathf.Sin(Mathf.Pi * open);
            float reach = distance * Mathf.Lerp(.12f, radius, open);
            float drop = distance * (-.43f * (1 - open) + bow * (.22f * direction.Y + .095f * uneven));
            drop -= .31f * bow * Mathf.Sin(Mathf.Pi * distance);
            float sink = .19f * distance * Mathf.SmoothStep(.77f + .12f * trailing, 1, progress);
            float fan = 1 + .14f * uneven + .11f * direction.X;
            float sway = .065f * reach * Mathf.Sin(19 * progress - 4 * trailing + uneven) * (1 - settling) * open;
            var openKnot = new Vector3(reach * (direction.X * fan + .17f * direction.Y), drop * (1 - settling) - sink + sway,
                direction.Y * reach * (.61f + .19f * trailing) - .31f * distance * trailing * bow);
            float spread = Mathf.Lerp(1, .42f, trailing);
            var heldKnot = (heldRim.GetValueOrDefault() * (1 - trailing)
                + new Vector3(direction.X * heldWidth * spread, -.42f * trailing, -.09f * trailing)) * distance;
            float free = heldRim.HasValue ? Mathf.SmoothStep(lag * .37f, .37f + lag, progress) : 1;
            // The rim's outward velocity continues through release while the folds closer to the handline lag behind it.
            var carried = rimMomentum * (carry * 2.3f * distance * distance * (1 - .58f * trailing));
            knots[index + 1] = heldKnot.Lerp(openKnot, free) + carried;
        }
        DrawStrands();
    }

    /// <summary>The center comes up first, and the wet weighted rim trails and draws in beneath it.</summary>
    internal void Haul(float gather, float sway) {
        for (int index = 0; index < directions.Length; index++) {
            var direction = directions[index];
            float distance = (index / Sectors + 1f) / Rings;
            float lag = .23f * distance;
            float drawn = Mathf.Clamp((gather - lag) / (1 - lag), 0, 1);
            float radius = distance * Mathf.Lerp(1.02f, .18f, drawn);
            float drop = -distance * Mathf.Lerp(.13f, .48f, drawn);
            float fold = distance * distance * sway;
            knots[index + 1] = new(direction.X * radius + .18f * fold, drop + .12f * direction.Y * fold,
                direction.Y * radius * Mathf.Lerp(.70f, 1, drawn) - .44f * fold);
        }
        DrawStrands();
    }

    internal static float RadiusAt(float distance) => Mathf.Clamp(.46f + .48f * distance, .46f, OpenRadius);

    internal Vector3 RimPoint(int contact) => Root.GlobalTransform * knots[Knot(Rings - 1, contact * Sectors / ContactPoints)];

    /// <summary>The current strand ribbon vertices before upload, at the dimensions the renderer uses.</summary>
    internal Aabb StrandBounds() {
        Aabb bounds = new();
        foreach (var vertex in twineVertices) bounds = bounds.Expand(vertex);
        foreach (var vertex in rimVertices) bounds = bounds.Expand(vertex);
        return bounds;
    }

    private static int Knot(int ring, int sector) => 1 + ring * Sectors + (sector + Sectors) % Sectors;

    private static Vector2[] MakeDirections() {
        var points = new Vector2[Rings * Sectors];
        for (int ring = 0; ring < Rings; ring++)
            for (int sector = 0; sector < Sectors; sector++)
                points[Knot(ring, sector) - 1] = Vector2.FromAngle((sector + .5f * (ring % 2)) * Mathf.Tau / Sectors);
        return points;
    }

    private void AddSurface(Vector3[] vertices, Material material) {
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        int[] indices = new int[vertices.Length / 4 * 6];
        for (int quad = 0; quad < vertices.Length / 4; quad++) {
            int v = quad * 4, i = quad * 6;
            indices[i] = v;
            indices[i + 1] = indices[i + 4] = v + 1;
            indices[i + 2] = indices[i + 3] = v + 2;
            indices[i + 5] = v + 3;
            vertices[v + 1] = Vector3.Right;
            vertices[v + 2] = Vector3.Up;
            vertices[v + 3] = Vector3.Right + Vector3.Up;
        }
        // The ribbons are thinner than a pixel at play distance, so they share the sheet's upward normal.
        var normals = new Vector3[vertices.Length];
        Array.Fill(normals, Vector3.Up);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        cloth.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, flags: Mesh.ArrayFormat.FlagUseDynamicUpdate);
        cloth.SurfaceSetMaterial(cloth.GetSurfaceCount() - 1, material);
    }

    private void DrawStrands() {
        WriteRibbons(twine, twineVertices, .0044f);
        WriteRibbons(rim, rimVertices, .010f);
        cloth.SurfaceUpdateVertexRegion(0, 0, MemoryMarshal.AsBytes(twineVertices.AsSpan()));
        cloth.SurfaceUpdateVertexRegion(1, 0, MemoryMarshal.AsBytes(rimVertices.AsSpan()));
    }

    private void WriteRibbons(Strand[] strands, Vector3[] vertices, float halfWidth) {
        for (int i = 0; i < strands.Length; i++) {
            var strand = strands[i];
            var from = knots[strand.From];
            var to = knots[strand.To];
            var axis = (to - from).Normalized();
            var width = axis.Cross(Mathf.Abs(axis.Y) > .91f ? Vector3.Right : Vector3.Up).Normalized() * halfWidth;
            WriteRibbon(vertices, i * 8, from, to, width);
            WriteRibbon(vertices, i * 8 + 4, from, to, axis.Cross(width));
        }
    }

    private static void WriteRibbon(Vector3[] vertices, int first, Vector3 from, Vector3 to, Vector3 width) {
        vertices[first] = from - width;
        vertices[first + 1] = from + width;
        vertices[first + 2] = to - width;
        vertices[first + 3] = to + width;
    }
}
