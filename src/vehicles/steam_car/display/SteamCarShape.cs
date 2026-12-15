using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Underframe, running gear, equipment and engine visible at their Workshop stages and on the road.</summary>
internal sealed class SteamCarShape {
    internal const float WheelRadius = .32f, Footwell = .53f;
    private static readonly Material steel = Metal("384d4a", .64f, .40f);
    private static readonly Material edge = Metal("778784", .52f, .45f);
    private static readonly Material tank = Metal("4c737c", .58f, .35f);
    private static readonly Material brass = Metal("b08e56", .46f, .52f);
    private static readonly Material rubber = Mat("292829", .97f);
    private static readonly Material leather = Mat("684332", .89f);
    private static readonly Material timber = Mat("a98250", .88f);
    private static readonly Material coal = Mat("26262c", .88f);
    private static readonly Vector3 across = new(0, 0, 90), forward = new(90, 0, 0);
    private static readonly TorusMesh steeringRim = new() { InnerRadius = .158f, OuterRadius = .193f, Rings = 12, RingSegments = 6 };

    private readonly Node3D frame, equipment;
    private readonly Node3D? stands;
    private readonly Node3D[] wheels = new Node3D[4], steering = new Node3D[2], cargo = new Node3D[SteamCars.CargoSlots];
    private readonly Node3D steeringWheel, coalLoad;
    private readonly SteamEngineShape engine;
    private (int Completed, bool Installed, int LoadedSlots, bool Coal)? shown;
    private float wheelAngle, steerAngle;

    internal SteamCarShape(Node3D parent, bool inWorkshop = false) {
        frame = Pivot(parent, Vector3.Zero);
        equipment = Pivot(parent, Vector3.Zero);
        if (inWorkshop) {
            stands = Pivot(parent, Vector3.Zero);
            foreach (float x in (ReadOnlySpan<float>)[-.55f, .55f])
                foreach (float z in (ReadOnlySpan<float>)[-.95f, .95f]) {
                    Box(stands, new(.30f, .045f, .30f), new(x, .0225f, z), steel);
                    Box(stands, new(.09f, .29f, .09f), new(x, .19f, z), steel);
                    Box(stands, new(.17f, .025f, .14f), new(x, .3475f, z), edge);
                }
        }
        foreach (float side in (ReadOnlySpan<float>)[-1, 1])
            Box(frame, new(.13f, .16f, 3.04f), new(.55f * side, .44f, 0), steel);
        foreach (float z in (ReadOnlySpan<float>)[-1.46f, -.76f, .32f, 1.42f])
            Box(frame, new(1.38f, .12f, .12f), new(0, .43f, z), z > 1 || z < -1 ? edge : steel);
        foreach (float z in (ReadOnlySpan<float>)[-1.08f, 1.08f]) {
            Cylinder(equipment, .058f, .058f, 1.61f, new(0, WheelRadius, z), edge, across, 8);
            for (int side = -1; side <= 1; side += 2) {
                int index = (z < 0 ? 0 : 2) + (side + 1) / 2;
                var hub = Pivot(equipment, new(.84f * side, WheelRadius, z));
                if (z > 0) steering[index - 2] = hub;
                var wheel = wheels[index] = Pivot(hub, Vector3.Zero);
                Cylinder(wheel, WheelRadius, WheelRadius, .19f, Vector3.Zero, rubber, across, 12);
                Cylinder(wheel, .235f, .235f, .202f, Vector3.Zero, steel, across, 12);
                Cylinder(wheel, .104f, .104f, .24f, Vector3.Zero, edge, across, 8);
                for (int spoke = 0; spoke < 3; spoke++)
                    Box(wheel, new(.021f, .045f, .40f), new(side * .104f, 0, 0), edge, new(spoke * 60, 0, 0));
            }
        }
        Box(equipment, new(1.19f, .07f, .60f), new(0, Footwell - .036f, .15f), steel);
        Box(equipment, new(.42f, .22f, .37f), new(0, .64f, SteamCars.DriverZ), steel);
        Box(equipment, new(.51f, .09f, .40f), new(0, .795f, SteamCars.DriverZ), leather);
        Box(equipment, new(.51f, .32f, .08f), new(0, .94f, SteamCars.DriverZ - .20f), leather, new(8, 0, 0));
        Cylinder(equipment, .031f, .036f, .735f, new(0, .888f, .252f), edge, new(-6, 0, 0), 8);
        steeringWheel = Pivot(equipment, new(0, 1.25f, .215f), new(62, 0, 0));
        Add(steeringWheel, steeringRim, rubber, Vector3.Zero);
        Box(steeringWheel, new(.34f, .026f, .035f), Vector3.Zero, edge);
        Box(steeringWheel, new(.035f, .026f, .17f), new(0, 0, -.085f), edge);
        Box(equipment, new(.76f, .07f, 1.39f), SteamCarAssembly.EngineMount - .032f * Vector3.Up, steel);

        // The tank and bunker stay on the car when the engine is removed.
        Cylinder(equipment, .205f, .205f, .77f, new(-.636f, .71f, .60f), tank, forward, 10);
        foreach (float z in (ReadOnlySpan<float>)[.30f, .90f])
            Cylinder(equipment, .215f, .215f, .05f, new(-.636f, .71f, z), edge, forward, 10);
        Cylinder(equipment, .072f, .072f, .045f, new(-.636f, .93f, .52f), brass, sides: 8);
        Box(equipment, new(.37f, .055f, .54f), new(.64f, .525f, .29f), steel);
        foreach (float x in (ReadOnlySpan<float>)[.47f, .81f])
            Box(equipment, new(.028f, .28f, .54f), new(x, .68f, .29f), edge);
        foreach (float z in (ReadOnlySpan<float>)[.035f, .55f])
            Box(equipment, new(.36f, .28f, .031f), new(.64f, .68f, z), steel);
        coalLoad = Pivot(equipment, new(.64f, .70f, .29f));
        for (int i = 0; i < 5; i++)
            Box(coalLoad, new(.13f, .18f, .18f), new((i % 2 - .5f) * .119f, (i % 3 - 1) * .026f, (i / 2 - 1) * .15f), coal, new(13, i * 24, 18));

        for (int i = -2; i <= 2; i++)
            Box(equipment, new(.29f, .063f, 1.04f), new(i * .297f, .59f, -.985f), timber);
        foreach (float x in (ReadOnlySpan<float>)[-.755f, .755f])
            Box(equipment, new(.067f, .22f, 1.07f), new(x, .722f, -.985f), timber);
        Box(equipment, new(1.52f, .22f, .062f), new(0, .722f, -1.48f), timber);
        for (int i = 0; i < cargo.Length; i++) {
            var at = new Vector3((i % 3 - 1) * .457f, .623f, i < 3 ? -1.22f : -.78f);
            cargo[i] = Add(equipment, CrateShape.Cargo, CrateShape.Timber, at, scale: new(.65f, .73f, .80f));
        }

        engine = new SteamEngineShape(parent);
        engine.Root.Position = SteamCarAssembly.EngineMount;
    }

    internal void Stage(int completed, bool installed, int loadedSlots = 0, bool loadedCoal = false) {
        var look = (completed, installed, loadedSlots, loadedCoal);
        if (shown == look) return;
        shown = look;
        frame.Visible = completed >= SteamCarAssembly.FrameFitted;
        equipment.Visible = completed >= SteamCarAssembly.EquipmentFitted;
        if (stands != null) stands.Visible = frame.Visible && !equipment.Visible;
        engine.ShowCompletedSteps(installed ? 4 : -1);
        for (int i = 0; i < cargo.Length; i++) cargo[i].Visible = i < loadedSlots;
        coalLoad.Visible = loadedCoal;
    }

    internal void Move(float distance, float turn, float dt) {
        if (distance != 0) {
            wheelAngle = Mathf.AngleDifference(0, wheelAngle + distance / WheelRadius);
            foreach (var wheel in wheels) wheel.Rotation = Vector3.Right * wheelAngle;
        }
        float next = Mathf.MoveToward(steerAngle, Mathf.Clamp(turn * 8, -.42f, .42f), 3f * dt);
        if (next == steerAngle) return;
        steerAngle = next;
        foreach (var hub in steering) hub.Rotation = Vector3.Up * steerAngle;
        var steeringTurn = steeringWheel.Rotation;
        steeringTurn.Y = steerAngle;
        steeringWheel.Rotation = steeringTurn;
    }

    internal void SeatDriver(Node3D parent, ActorRig rig) {
        var root = parent.GlobalTransform.TranslatedLocal(new(0, Footwell, SteamCars.DriverZ));
        rig.Root.GlobalTransform = root;
        var pose = ActorAnimation.OnFeet(new Pose(Hips: .36f, Lean: 4, Sway: 0), .40f, .40f);
        var grips = steeringWheel.GlobalTransform;
        var (l, rollL) = ArmReach.Reaching(pose, grips * new Vector3(.174f, 0, 0), root, left: true, elbowToward: new(.65f, -1, -.2f));
        var (r, rollR) = ArmReach.Reaching(l, grips * new Vector3(-.174f, 0, 0), root, elbowToward: new(-.65f, -1, -.2f));
        rig.Show(r with { ArmRollL = rollL, ArmRollR = rollR }, null, false);
    }
}
