using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>One Steam engine, with the same cast parts in the bay, on the ground and in its icons.</summary>
internal sealed class SteamEngineShape {
    private static readonly StandardMaterial3D frame = Metal("46665e", .61f, .31f);
    private static readonly StandardMaterial3D cast = Metal("566361", .78f, .38f);
    private static readonly StandardMaterial3D machined = Metal("8c9b96", .48f, .49f);
    private static readonly StandardMaterial3D copper = Metal("ab7449", .53f, .49f);
    private static readonly StandardMaterial3D bore = Metal("2b3130", .84f, .25f);
    private static readonly Vector3 along = new(90, 0, 0), across = new(0, 0, 90);
    private static readonly TorusMesh rim = new() { InnerRadius = .246f, OuterRadius = .32f, Rings = 12, RingSegments = 6 };
    private static readonly TorusMesh lightRim = new() { InnerRadius = .246f, OuterRadius = .32f, Rings = 10, RingSegments = 4 };
    private readonly Node3D bed, cylinder, flywheel, fittings;
    private int shown = 4;

    internal Node3D Root { get; }

    internal SteamEngineShape(Node3D? mount = null) {
        Root = new Node3D();
        mount?.AddChild(Root);
        bed = Pivot(Root, Vector3.Zero);
        Box(bed, new(.72f, .13f, 1.28f), new(0, .125f, 0), frame);
        foreach (float x in (System.ReadOnlySpan<float>)[-.31f, .31f])
            Box(bed, new(.16f, .10f, 1.34f), new(x, .055f, 0), cast);
        Box(bed, new(.44f, .20f, .41f), new(0, .27f, -.30f), frame);
        Box(bed, new(.24f, .28f, .23f), new(0, .30f, .29f), frame);
        cylinder = BuildCylinder();
        Root.AddChild(cylinder);
        cylinder.Position = SteamEngines.CylinderAt;
        flywheel = BuildFlywheel();
        Root.AddChild(flywheel);
        flywheel.Position = SteamEngines.FlywheelAt;
        fittings = Pivot(Root, Vector3.Zero);
        var brace = SteamEngines.Project.PushAt;
        Box(fittings, new(.55f, .045f, .045f), brace, machined);
        foreach (float x in (System.ReadOnlySpan<float>)[-.25f, .25f])
            Box(fittings, new(.038f, .53f, .038f), new(x, .447f, brace.Z), frame);
        Cylinder(fittings, .029f, .029f, .43f, new(0, .51f, .18f), machined, along, 6);
        Box(fittings, new(.08f, .06f, .24f), new(.078f, .51f, .26f), machined);
        Box(fittings, new(.11f, .10f, .18f), new(-.18f, .68f, -.30f), copper);
        Cylinder(fittings, .028f, .028f, .22f, new(-.18f, .76f, -.27f), copper, sides: 6);
        Cylinder(fittings, .045f, .045f, .049f, new(-.18f, .88f, -.27f), copper, sides: 8);
    }

    internal void ShowCompletedSteps(int steps) {
        if (shown == steps) return;
        shown = steps;
        Root.Visible = steps >= 0;
        bed.Visible = steps >= 1;
        cylinder.Visible = steps >= 2;
        flywheel.Visible = steps >= 3;
        fittings.Visible = steps >= 4;
    }

    internal static Node3D BuildCylinder() {
        var root = new Node3D();
        Cylinder(root, .172f, .172f, .36f, Vector3.Up * .172f, cast, along, 10);
        foreach (float z in (System.ReadOnlySpan<float>)[-.19f, .19f])
            Cylinder(root, .19f, .19f, .044f, new(0, .172f, z), machined, along, 10);
        Cylinder(root, .097f, .097f, .015f, new(0, .172f, .218f), bore, along, 8);
        return root;
    }

    internal static Node3D BuildFlywheel(bool light = false) {
        var root = new Node3D();
        var wheel = Pivot(root, Vector3.Up * .32f);
        Add(wheel, light ? lightRim : rim, cast, Vector3.Zero, across);
        for (int i = 0; i < 3; i++)
            Box(wheel, new(.044f, .058f, .52f), Vector3.Zero, cast, new(i * 60, 0, 0));
        Cylinder(wheel, .095f, .095f, .125f, Vector3.Zero, machined, across, 8);
        return root;
    }
}
