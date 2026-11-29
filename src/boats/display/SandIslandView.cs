using Godot;

namespace ChopChopMeow;

/// <summary>The offshore sand uses the mainland beach's rippled photoscan and darkens at the waterline.</summary>
internal static class SandIslandView {
    internal static MeshInstance3D Build(Node3D parent) {
        var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        var sand = ShoreLook.Sand;
        const int half = 20;
        const float spacing = .55f;
        for (int z = -half; z <= half; z++)
            for (int x = -half; x <= half; x++) {
                var offset = new Vector2(x, z) * spacing;
                float height = -SandIsland.Bed(SandIsland.Centre + offset, 6);
                float shade = Mathf.Lerp(sand.Wet, 1, Mathf.SmoothStep(.02f, .52f, height));
                surface.SetColor(new Color(shade, shade, shade));
                surface.SetUV((SandIsland.Centre + offset) / sand.Tile);
                surface.AddVertex(new Vector3(offset.X, height, offset.Y));
            }
        const int width = 2 * half + 1;
        for (int z = 0; z < width - 1; z++)
            for (int x = 0; x < width - 1; x++) {
                int a = z * width + x, b = a + 1, c = a + width, d = c + 1;
                surface.AddIndex(a); surface.AddIndex(b); surface.AddIndex(d);
                surface.AddIndex(a); surface.AddIndex(d); surface.AddIndex(c);
            }
        surface.GenerateNormals();
        surface.GenerateTangents();
        var node = new MeshInstance3D {
            Name = "SandIsland",
            Mesh = surface.Commit(),
            Position = new Vector3(SandIsland.Centre.X, 0, SandIsland.Centre.Y),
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
