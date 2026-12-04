using Godot;

namespace ChopChopMeow;

/// <summary>Entrance daylight and the bounded view outdoors, with no skylight elsewhere in the tunnel.</summary>
internal sealed partial class TunnelLightView : Node3D {
    private static readonly StringName Radiance = "radiance";
    private static readonly Shader Outside = GD.Load<Shader>("res://assets/environment/cave/exit_daylight.gdshader");
    private readonly CaveMouthLight valley = new(TunnelTerrain.ValleyEnd, TunnelTerrain.Inward, false);
    private readonly CaveMouthLight badlands = new(TunnelTerrain.BadlandsEnd, -TunnelTerrain.Inward, false);
    private readonly ShaderMaterial outsideValley = new() { Shader = Outside }, outsideBadlands = new() { Shader = Outside };
    private readonly MeshInstance3D[] valleyWindow = new MeshInstance3D[2], badlandsWindow = new MeshInstance3D[2];
    public override void _Ready() {
        AddChild(valley); AddChild(badlands);
        for (int i = 0; i < 2; i++) {
            valleyWindow[i] = Window(-.14f, i == 1, outsideValley);
            badlandsWindow[i] = Window(TunnelTerrain.Length + .14f, i == 1, outsideBadlands);
        }
    }

    internal void Update(World world, bool inside, bool firstPerson, Color color) {
        var project = world.Tunnel;
        float sunlight = inside ? CaveDaylight.Sunlight(world.DayPhase, world.Data.Sunset) : 0;
        bool farOpen = FarOpen(project);
        valley.Show(sunlight, 1, 1, color, false);
        badlands.Show(farOpen ? sunlight : 0, 1, 1, color, false);
        ShowWindows(valleyWindow, outsideValley, inside && firstPerson, project.WidenedLength > 0, sunlight, color);
        ShowWindows(badlandsWindow, outsideBadlands, inside && firstPerson && farOpen,
            project.WidenedLength >= TunnelTerrain.Length, sunlight, color);
    }

    private static bool FarOpen(TunnelProject project) => project.OpenLength >= TunnelTerrain.Length
        && (project.WidenedLength < TunnelTerrain.Length || project.ClearedLength >= TunnelTerrain.Length);

    private MeshInstance3D Window(float along, bool wide, ShaderMaterial material) {
        var node = new MeshInstance3D {
            Mesh = TunnelShape.Daylight(along, wide),
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        AddChild(node);
        return node;
    }

    private static void ShowWindows(MeshInstance3D[] windows, ShaderMaterial material, bool show, bool wide, float sunlight, Color color) {
        windows[0].Visible = show && !wide;
        windows[1].Visible = show && wide;
        if (show) material.SetShaderParameter(Radiance, new Vector3(color.R, color.G, color.B) * sunlight);
    }
}
