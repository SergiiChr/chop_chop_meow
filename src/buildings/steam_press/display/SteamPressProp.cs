using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>A welded press with a removable engine, sliding die and operator handles.</summary>
internal sealed class SteamPressProp : HearthProp {
    private static readonly StandardMaterial3D Frame = Metal("476661", .62f, .38f), Steel = Metal("9daba9", .49f, .55f),
        Iron = Metal("323b3b", .72f, .35f), Brass = Metal("bd9160", .47f, .47f), Concrete = Mat("77756b", .94f);
    private static readonly Vector3 Crosswise = new(0, 0, 90), EngineMount = new(.72f, .32f, -.07f);
    private readonly SteamEngineShape engine;
    private readonly Node3D slide, handles, stock;
    private float flywheelAngle;

    internal float Down { get; private set; }
    // The left hand is on the operator's left when they face towards negative Z.
    internal Vector3 LeftGrip => handles.ToGlobal(new(-.16f, .18f, .24f));
    internal Vector3 RightGrip => handles.ToGlobal(new(.16f, .18f, .24f));

    internal SteamPressProp(bool installed) {
        var foundation = SteamPresses.FoundationSize;
        var center = SteamPresses.FoundationCenter;
        Box(Body, new(foundation.X, .13f, foundation.Y), new(center.X, .065f, center.Y), Concrete);
        Box(Body, new(1.82f, .19f, 1.33f), new(.14f, .225f, -.07f), Iron);
        Box(Body, new(1.18f, .46f, .65f), new(-.19f, .55f, 0), Frame);
        Box(Body, new(1.10f, .10f, .74f), new(-.19f, .80f, .04f), Iron);
        foreach (float x in (System.ReadOnlySpan<float>)[-.67f, .29f]) {
            Box(Body, new(.13f, .70f, .27f), new(x, 1.15f, -.19f), Frame);
            Cylinder(Body, .038f, .038f, .44f, new(x * .80f - .035f, 1.18f, .16f), Steel, sides: 8);
        }
        Box(Body, new(1.15f, .24f, .48f), new(-.19f, 1.52f, -.065f), Frame);
        Box(Body, new(.38f, .075f, .063f), new(-.19f, 1.54f, .195f), Brass);
        slide = Pivot(Body, new(-.19f, 1.225f, .155f));
        Cylinder(slide, .077f, .077f, .32f, new(0, .14f, 0), Steel, sides: 10);
        Box(slide, new(.66f, .115f, .31f), Vector3.Zero, Steel);
        Box(Body, new(.69f, .055f, .33f), new(-.19f, .8775f, .155f), Steel);
        stock = Pivot(Body, new(-.19f, .905f, .155f));
        stock.Visible = false;
        Box(stock, new(.55f, .062f, .21f), new(0, .031f, 0), Brass);
        Box(Body, new(.45f, .16f, .30f), new(0, .66f, .42f), Frame);
        handles = Pivot(Body, new(0, .81f, .55f));
        foreach (float x in (System.ReadOnlySpan<float>)[-.16f, .16f]) {
            Box(handles, new(.035f, .038f, .27f), new(x, .155f, .115f), Iron, new(-10, 0, 0));
            Cylinder(handles, .034f, .034f, .11f, new(x, .18f, .24f), Brass, Crosswise, 8);
        }
        var mount = Pivot(Body, EngineMount);
        mount.Rotation = Vector3.Up * Mathf.Pi;
        engine = new SteamEngineShape(mount);
        engine.Root.Visible = installed;
        Vent = mount.Transform * SteamEngineShape.Exhaust;
    }

    internal void Show(bool installed, bool loaded, bool running, float stroke, float dt) {
        if (engine.Root.Visible != installed) engine.Root.Visible = installed;
        if (stock.Visible != loaded) stock.Visible = loaded;
        if (running) flywheelAngle = (flywheelAngle + dt * Mathf.Tau * 2) % Mathf.Tau;
        engine.TurnFlywheel(flywheelAngle);
        Down = Mathf.MoveToward(Down, running ? stroke : 0, dt * 9);
        slide.Position = new(-.19f, 1.225f - .20f * Down, .155f);
        stock.Scale = new(1, 1 - .45f * Down, 1);
        handles.Rotation = new(-.24f * Down, 0, 0);
    }
}
