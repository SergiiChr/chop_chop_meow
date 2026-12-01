using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>The valley's meadow grass, scanned stones and textured Tree3D foliage reused on the steppe.</summary>
internal static class BadlandsPlants {
    internal static readonly Mesh Grass = WorldView.MeadowMesh();
    internal static readonly Material GrassMaterial = new StandardMaterial3D {
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        Roughness = .96f,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };
    private static readonly Dictionary<ShaderMaterial, ShaderMaterial> dryLeaves = new();

    internal static Node3D Foliage(int kind, int variant, bool dry) {
        var root = new Node3D();
        Tree3DShape.Add(root, kind, variant);
        if (!dry) return root;
        for (int i = 0; i < root.GetChildCount(); i++) {
            if (root.GetChild(i) is not MeshInstance3D { MaterialOverride: ShaderMaterial leaves } mesh) continue;
            if (!dryLeaves.TryGetValue(leaves, out var tinted)) {
                tinted = (ShaderMaterial)leaves.Duplicate();
                tinted.SetShaderParameter("albedo", new Color("c0b181"));
                dryLeaves.Add(leaves, tinted);
            }
            mesh.MaterialOverride = tinted;
        }
        return root;
    }
}
