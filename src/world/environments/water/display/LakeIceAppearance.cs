using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>A sheet of ice cut to the lake's shoreline. The clock moves the frost front over the lake and each hole.</summary>
internal sealed class LakeIceAppearance {
    private const int MaskSize = 36;
    private static readonly Vector2I MaskOrigin = Terrain.TileAt(Terrain.Lake) - Vector2I.One * (MaskSize / 2);
    private static readonly StringName Clock = "ice_clock";
    private readonly MeshInstance3D surface;
    private readonly Node3D lilyPads;
    private readonly FishSchoolView fish;
    private readonly Image mask = Image.CreateEmpty(MaskSize, MaskSize, false, Image.Format.Rgbaf);
    private readonly ImageTexture maskTexture;
    private readonly ShaderMaterial material;
    private HashSet<int>? shown;
    private Dictionary<int, int>? patches;
    private Dictionary<int, IceCrack>? cracks;
    private int revision;

    internal LakeIceAppearance(Node3D parent, Node3D warm, Mesh mesh, Node3D lilyPads, bool still) {
        this.lilyPads = lilyPads;
        mask.Fill(default);
        maskTexture = ImageTexture.CreateFromImage(mask);
        material = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/environment/lake/lake_ice.gdshader"), RenderPriority = 2 };
        material.SetShaderParameter("ice_sites", maskTexture);
        material.SetShaderParameter("mask_offset", Terrain.Lake - (Vector2)MaskOrigin);
        material.SetShaderParameter("hole_radius", LakeIce.HoleRadius);
        material.SetShaderParameter("freeze_hours", new Vector3(LakeIce.FreezeHours, LakeIce.HoleFreezeHours, LakeIce.ThickenHours));
        material.SetShaderParameter("struggle", new Vector3(IceFall.FirstSlip, IceFall.SecondSlip, IceFall.Seconds));
        material.SetShaderParameter("crack_seconds", IceCrack.Seconds);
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

    private static Vector2I Pixel(int site) => (Vector2I)LakeIce.Center(site) - MaskOrigin;

    internal void Sync(World world) {
        var ice = world.LakeIce;
        if (surface.Visible != ice.Frozen) {
            surface.Visible = ice.Frozen;
            lilyPads.Visible = !ice.Frozen;
        }
        if (!ice.Frozen) return;
        fish.Sync(world.FishSchools, world.Time);
        material.SetShaderParameter(Clock, new Vector2(ice.WinterHours, world.Time));
        if (shown == ice.OpenHoles && patches == world.S.RefreezingIce && cracks == world.S.IceCracks && revision == ice.Revision) return;
        shown = ice.OpenHoles;
        patches = world.S.RefreezingIce;
        cracks = world.S.IceCracks;
        revision = ice.Revision;
        // Red carries the hour the rim started freezing, or -1 for an open hole.
        mask.Fill(default);
        if (shown != null) foreach (int site in shown) mask.SetPixelv(Pixel(site), new Color(-1, 0, 0, 0));
        if (patches != null) foreach (var (site, day) in patches) mask.SetPixelv(Pixel(site), new Color((day - 1) * 24, 0, 0, 0));
        if (cracks != null) foreach (var (site, crack) in cracks) {
            var pixel = Pixel(site);
            mask.SetPixelv(pixel, new Color(mask.GetPixelv(pixel).R, crack.Load, crack.Since, 0));
        }
        foreach (var player in world.Players) {
            if (player.IceFall is not { } fall) continue;
            var pixel = Pixel(LakeIce.SiteAt(player.Pos));
            mask.SetPixelv(pixel, new Color(mask.GetPixelv(pixel).R, 0, 0, fall.StartedAt));
        }
        maskTexture.Update(mask);
    }
}
