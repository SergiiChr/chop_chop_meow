using Godot;

namespace ChopChopMeow;

/// <summary>A sheet of ice cut to the lake's shoreline, with an opening wherever the world has an ice hole.</summary>
internal sealed class LakeIceAppearance {
    internal const float Level = Terrain.LakeLevel + .065f;
    private static readonly StringName OpenHoles = "open_holes";
    private readonly MeshInstance3D surface;
    private readonly Node3D lilyPads;
    private readonly ShaderMaterial material;
    private ulong shown;

    internal LakeIceAppearance(Node3D parent, Node3D warm, Mesh mesh, Node3D lilyPads) {
        this.lilyPads = lilyPads;
        material = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/environment/lake/lake_ice.gdshader") };
        var centers = new Vector2[LakeIce.Sites];
        for (int site = 0; site < centers.Length; site++) centers[site] = LakeIce.Center(site) - Terrain.Lake;
        material.SetShaderParameter("hole_centers", centers);
        material.SetShaderParameter("hole_radius", LakeIce.HoleRadius);
        surface = new MeshInstance3D {
            Name = "LakeIce",
            Mesh = mesh,
            MaterialOverride = material,
            Position = new Vector3(Terrain.Lake.X, Level, Terrain.Lake.Y),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        parent.AddChild(surface);
        warm.AddChild(new MeshInstance3D {
            Mesh = LakeAppearance.Grid([0, 1], [0, 1], (x, z) => new Vector3(x, 0, z)),
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    internal void Sync(LakeIce ice) {
        bool frozen = ice.Frozen;
        if (surface.Visible != frozen) {
            surface.Visible = frozen;
            lilyPads.Visible = !frozen;
        }
        ulong open = ice.OpenHoles;
        if (shown == open) return;
        shown = open;
        material.SetShaderParameter(OpenHoles, new Vector2I(unchecked((int)open), unchecked((int)(open >> 32))));
    }
}
