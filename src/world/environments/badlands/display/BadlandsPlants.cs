using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>The valley's meadow grass, scanned stones and textured Tree3D foliage reused on the steppe, and reeds like the lake's.</summary>
internal static class BadlandsPlants {
    internal static readonly Mesh Grass = WorldView.MeadowMesh();
    internal static readonly Mesh Reeds = ReedClump();
    internal static readonly Material GrassMaterial = new StandardMaterial3D {
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        Roughness = .96f,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };
    private static readonly Dictionary<ShaderMaterial, ShaderMaterial> dryLeaves = new();

    /// <summary>Seven thin stalks, every third with a cattail, in the lake reeds' sizes and colours.</summary>
    private static ArrayMesh ReedClump() {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        var random = new Random(77);
        var stalk = new Color("6b8a3e");
        var cattail = new Color("6e4a2e");
        for (int i = 0; i < 7; i++) {
            var foot = new Vector3(Next() - .5f, 0, Next() - .5f) * .6f;
            float height = .7f + Next() * .6f;
            var top = foot + new Vector3(Next() - .5f, 0, Next() - .5f) * (height * .24f) + Vector3.Up * height;
            Tube(foot, top, .02f, .01f, stalk);
            var along = (top - foot).Normalized();
            if (i % 3 == 0) Tube(top - along * .13f, top + along * .03f, .035f, .035f, cattail);
        }
        return mesh.Commit();

        float Next() => (float)random.NextDouble();

        void Tube(Vector3 from, Vector3 to, float wide, float narrow, Color tint) {
            const int sides = 4;
            var up = (to - from).Normalized();
            var right = up.Cross(Vector3.Back).Normalized();
            var forward = up.Cross(right);
            for (int side = 0; side < sides; side++) {
                Vector3 a = Around(side), b = Around(side + 1);
                mesh.SetColor(tint);
                mesh.SetNormal((a + b).Normalized());
                mesh.AddVertex(from + a * wide); mesh.AddVertex(to + a * narrow); mesh.AddVertex(to + b * narrow);
                mesh.AddVertex(from + a * wide); mesh.AddVertex(to + b * narrow); mesh.AddVertex(from + b * wide);
            }

            Vector3 Around(int side) => right * MathF.Cos(side * Mathf.Tau / sides) + forward * MathF.Sin(side * Mathf.Tau / sides);
        }
    }

    internal static Node3D Foliage(int kind, int variant, bool dry) {
        var root = new Node3D();
        Tree3DShape.Add(root, kind, variant);
        if (dry) Dry(root);
        return root;
    }

    /// <summary>Gives the leaves among a plant's direct children the steppe's dry straw colour.</summary>
    internal static void Dry(Node3D plant) {
        for (int i = 0; i < plant.GetChildCount(); i++) {
            if (plant.GetChild(i) is not MeshInstance3D { MaterialOverride: ShaderMaterial leaves } mesh) continue;
            if (!dryLeaves.TryGetValue(leaves, out var tinted)) {
                tinted = (ShaderMaterial)leaves.Duplicate();
                tinted.SetShaderParameter("albedo", new Color("c0b181"));
                dryLeaves.Add(leaves, tinted);
            }
            mesh.MaterialOverride = tinted;
        }
    }
}
