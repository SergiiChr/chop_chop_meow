using Godot;

namespace ChopChopMeow;

/// <summary>The same daylight as the cave mouths, through the open parts of the tunnel entrances.</summary>
internal sealed partial class TunnelLightView : Node3D {
    private CaveMouthLight valley = null!, badlands = null!;

    public override void _Ready() {
        var narrow = TunnelShape.Daylight(false);
        var wide = TunnelShape.Daylight(true);
        var lined = TunnelShape.Daylight(true, lined: true);
        valley = new CaveMouthLight(TunnelTerrain.ValleyEnd, TunnelTerrain.Inward, narrow, wide, skyDepth: 0, linedMesh: lined);
        badlands = new CaveMouthLight(TunnelTerrain.BadlandsEnd, -TunnelTerrain.Inward, narrow, wide, skyDepth: 0, linedMesh: lined);
        AddChild(valley); AddChild(badlands);
    }

    internal void Update(World world, bool inside, Color color, Vector2 visibleFloor) {
        var project = world.Tunnel;
        float sunlight = inside ? CaveDaylight.Sunlight(world.DayPhase, world.Data.Sunset) : 0;
        float farOpening = visibleFloor.X > 0 && project.OpenLength >= TunnelTerrain.Length ? 1 : project.BadlandsDaylightOpening;
        valley.Show(visibleFloor.X <= 0 ? sunlight : 0, 1, 1, color, inside, wide: project.WidenedLength > 0, lined: project.LiningProgress > 0);
        badlands.Show(sunlight, 1, 1, color, inside, wide: project.WidenedLength >= TunnelTerrain.Length, topOpening: farOpening, lined: project.Stage == TunnelStage.Complete);
    }
}
