using Godot;

namespace ChopChopMeow;

/// <summary>The offshore sand uses the mainland beach's rippled photoscan and darkens at the waterline.</summary>
internal static class SandIslandView {
    private const int Half = 22, Width = Half * 2 + 1;
    private const float Spacing = .5f;
    private static readonly Vector2 Corner = SandIsland.Centre.Round() - Vector2.One * (Half * Spacing);
    private static readonly Vector3[] Vertices = SurfaceVertices();

    private static Vector3[] SurfaceVertices() {
        var vertices = new Vector3[Width * Width];
        for (int z = 0; z < Width; z++)
            for (int x = 0; x < Width; x++) {
                var at = Corner + new Vector2(x, z) * Spacing;
                vertices[z * Width + x] = new Vector3(at.X, -SandIsland.Bed(at, 6), at.Y);
            }
        return vertices;
    }

    /// <summary>Finds the actual raised sand under the shovel pointer, rather than projecting it down to sea level.</summary>
    internal static bool RaySurface(Vector3 origin, Vector3 direction, out Vector2 at) {
        at = default;
        if (direction.Y >= -1e-5f || origin.Y <= 0) return false;
        float first = Mathf.Max(0, (1.2f - origin.Y) / direction.Y), last = -origin.Y / direction.Y;
        var start = origin + direction * first; var end = origin + direction * last;
        var a = (new Vector2(start.X, start.Z) - Corner) / Spacing;
        var b = (new Vector2(end.X, end.Z) - Corner) / Spacing;
        float nearest = last;
        for (int z = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.Y, b.Y))); z <= Mathf.Min(Width - 2, Mathf.FloorToInt(Mathf.Max(a.Y, b.Y))); z++)
            for (int x = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.X, b.X))); x <= Mathf.Min(Width - 2, Mathf.FloorToInt(Mathf.Max(a.X, b.X))); x++) {
                int i = z * Width + x;
                Intersect(Vertices[i], Vertices[i + 1], Vertices[i + Width + 1]);
                Intersect(Vertices[i], Vertices[i + Width + 1], Vertices[i + Width]);
            }
        if (nearest == last) return false;
        var point = origin + direction * nearest;
        at = new Vector2(point.X, point.Z);
        return true;

        void Intersect(Vector3 p, Vector3 q, Vector3 r) {
            var side = q - p; var other = r - p;
            var cross = direction.Cross(other);
            float d = side.Dot(cross);
            if (Mathf.Abs(d) < 1e-6f) return;
            var from = origin - p;
            float u = from.Dot(cross) / d;
            if (u < 0 || u > 1) return;
            var off = from.Cross(side);
            float v = direction.Dot(off) / d;
            if (v < 0 || u + v > 1) return;
            float t = other.Dot(off) / d;
            if (t >= first && t < nearest) nearest = t;
        }
    }

    internal static MeshInstance3D Build(Node3D parent) {
        var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        var sand = ShoreLook.Sand;
        foreach (var vertex in Vertices) {
            float shade = Mathf.Lerp(sand.Wet, 1, Mathf.SmoothStep(.02f, .52f, vertex.Y));
            surface.SetColor(new Color(shade, shade, shade));
            surface.SetUV(new Vector2(vertex.X, vertex.Z) / sand.Tile);
            surface.AddVertex(vertex);
        }
        for (int z = 0; z < Width - 1; z++)
            for (int x = 0; x < Width - 1; x++) {
                int a = z * Width + x, b = a + 1, c = a + Width, d = c + 1;
                surface.AddIndex(a); surface.AddIndex(b); surface.AddIndex(d);
                surface.AddIndex(a); surface.AddIndex(d); surface.AddIndex(c);
            }
        surface.GenerateNormals();
        surface.GenerateTangents();
        var node = new MeshInstance3D {
            Name = "SandIsland",
            Mesh = surface.Commit(),
            Visible = false,
            MaterialOverride = new StandardMaterial3D {
                AlbedoTexture = ShorelineAppearance.Map(sand, "albedo"),
                VertexColorUseAsAlbedo = true,
                NormalEnabled = true,
                NormalTexture = ShorelineAppearance.Map(sand, "normal"),
                Roughness = 1,
                MetallicSpecular = .12f
            }
        };
        parent.AddChild(node);
        return node;
    }
}
