using Godot;

namespace ChopChopMeow;

/// <summary>Entrance daylight and the bounded view outdoors, with no skylight elsewhere in the tunnel.</summary>
internal sealed partial class TunnelLightView : Node3D {
    internal const uint PlayerLayer = 1u << 15;
    private const float DaylightReach = 8;
    private static readonly StringName Radiance = "radiance";
    private static readonly Shader Outside = GD.Load<Shader>("res://assets/environment/cave/exit_daylight.gdshader");
    private readonly CaveMouthLight valley = new(TunnelTerrain.ValleyEnd, TunnelTerrain.Inward, false);
    private readonly CaveMouthLight badlands = new(TunnelTerrain.BadlandsEnd, -TunnelTerrain.Inward, false);
    private readonly ShaderMaterial outsideValley = new() { Shader = Outside }, outsideBadlands = new() { Shader = Outside };
    private readonly MeshInstance3D[] valleyWindow = new MeshInstance3D[2], badlandsWindow = new MeshInstance3D[2];
    private readonly OmniLight3D playerFill = new() {
        LightCullMask = PlayerLayer,
        OmniRange = 2.5f,
        OmniAttenuation = 1.25f,
        LightEnergy = .36f,
        LightColor = new Color("d8ddef"),
        LightVolumetricFogEnergy = 0,
        Visible = false,
    };

    public override void _Ready() {
        AddChild(valley); AddChild(badlands); AddChild(playerFill);
        for (int i = 0; i < 2; i++) {
            valleyWindow[i] = Window(-.14f, i == 1, outsideValley);
            badlandsWindow[i] = Window(TunnelTerrain.Length + .14f, i == 1, outsideBadlands);
        }
    }

    internal static void ReceivePlayer(Node root) {
        if (root is GeometryInstance3D part) part.Layers |= PlayerLayer;
        for (int i = 0; i < root.GetChildCount(); i++) ReceivePlayer(root.GetChild(i));
    }

    internal static bool DarkAt(World world, Vector2 at) {
        float daylight = CaveDaylight.Sunlight(world.DayPhase, world.Data.Sunset);
        float distance = TunnelTerrain.Along(at);
        float fromMouth = FarOpen(world.Tunnel) ? Mathf.Min(distance, TunnelTerrain.Length - distance) : distance;
        return daylight * (1 - Mathf.SmoothStep(1.25f, DaylightReach, fromMouth)) < .22f;
    }

    internal void Update(World world, bool inside, bool firstPerson, Vector3 cameraBack, Color color) {
        var project = world.Tunnel;
        float sunlight = inside ? CaveDaylight.Sunlight(world.DayPhase, world.Data.Sunset) : 0;
        bool farOpen = FarOpen(project);
        valley.Show(sunlight, 1, 1, color, false);
        badlands.Show(farOpen ? sunlight : 0, 1, 1, color, false);
        ShowWindows(valleyWindow, outsideValley, inside && firstPerson, project.WidenedLength > 0, sunlight, color);
        ShowWindows(badlandsWindow, outsideBadlands, inside && firstPerson && farOpen,
            project.WidenedLength >= TunnelTerrain.Length, sunlight, color);
        playerFill.Visible = inside && !firstPerson;
        if (playerFill.Visible) playerFill.Position = WorldView.To3(world.Player, .95f) + cameraBack * .65f;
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
