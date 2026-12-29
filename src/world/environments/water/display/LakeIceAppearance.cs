using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>A sheet of ice cut to the lake's shoreline, with an opening wherever the world has an ice hole.</summary>
internal sealed class LakeIceAppearance {
    private const int MaskSize = 36;
    private static readonly Vector2I MaskOrigin = Terrain.TileAt(Terrain.Lake) - Vector2I.One * (MaskSize / 2);
    private readonly MeshInstance3D surface;
    private readonly Node3D lilyPads;
    private readonly FishSchoolView fish;
    private readonly Image mask = Image.CreateEmpty(MaskSize, MaskSize, false, Image.Format.R8);
    private readonly ImageTexture maskTexture;
    private HashSet<int>? shown;
    private int shownCount;

    internal LakeIceAppearance(Node3D parent, Node3D warm, Mesh mesh, Node3D lilyPads, bool still) {
        this.lilyPads = lilyPads;
        maskTexture = ImageTexture.CreateFromImage(mask);
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/environment/lake/lake_ice.gdshader") };
        material.SetShaderParameter("open_holes", maskTexture);
        material.SetShaderParameter("mask_offset", Terrain.Lake - (Vector2)MaskOrigin);
        material.SetShaderParameter("hole_radius", LakeIce.HoleRadius);
        if (still) LakeAppearance.SetWaveTime(material, (float)LakeAppearance.WaveTime(still));
        fish = new FishSchoolView(material, FishingWater.Lake);
        surface = new MeshInstance3D {
            Name = "LakeIce",
            Mesh = mesh,
            MaterialOverride = material,
            Position = new Vector3(Terrain.Lake.X, LakeIce.Level, Terrain.Lake.Y),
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

    internal void Sync(World world) {
        bool frozen = world.LakeIce.Frozen;
        if (surface.Visible != frozen) {
            surface.Visible = frozen;
            lilyPads.Visible = !frozen;
        }
        if (frozen) fish.Sync(world.FishSchools, world.Time);
        var open = world.LakeIce.OpenHoles;
        int count = open?.Count ?? 0;
        if (shown == open && shownCount == count) return;
        shown = open;
        shownCount = count;
        mask.Fill(Colors.Black);
        if (open != null) foreach (int site in open) {
            var pixel = (Vector2I)LakeIce.Center(site) - MaskOrigin;
            mask.SetPixelv(pixel, Colors.White);
        }
        maskTexture.Update(mask);
    }
}
