using Godot;
using static ChopChopMeow.MetalShape;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The flanged cylinder and flywheel fit above a horizontal boiler on two saddles.</summary>
internal sealed class SteamEngineShape {
    private const string Jacket = "467469", Iron = "394447", Steel = "8e9a96", Brass = "d59a53", Black = "24292c";
    private static readonly StandardMaterial3D metal = Vertex(Surface.Metal, .52f, .39f);
    private static readonly StandardMaterial3D frame = Metal(Iron, .6f, .4f), bright = Metal(Steel, .5f, .44f), brass = Metal(Brass, .5f, .48f);
    private static readonly Vector3 along = new(90, 0, 0), across = new(0, 0, 90);
    private static readonly Vector3 ChimneyBase = new(0, .445f, -.582f);
    private const float CrankRadius = .07f, CrankGap = .086f, RodLength = .19f, PistonLength = .21f;
    private static ArrayMesh? boiler, stack, barrel, wheelMesh, shelfWheel;
    private readonly Node3D bed, cylinder, flywheel, fittings;
    internal static readonly Vector3 Exhaust = ChimneyBase + Vector3.Up * .912f;
    internal const string Chuff = "steam_engine_chuff";
    private readonly Node3D crank, crankRod, piston;
    private int shown = 4;
    private float phase;

    internal Node3D Root { get; }
    internal Node3D Flywheel => flywheel;
    internal static Vector3 FlywheelCenter => SteamEngines.FlywheelAt + Vector3.Up * WheelRadius;

    internal SteamEngineShape(Node3D? mount = null, bool lightFlywheel = false) {
        Root = new Node3D();
        mount?.AddChild(Root);
        bed = Pivot(Root, Vector3.Zero);
        Add(bed, boiler ??= Boiler(), metal, new(0, .445f, 0), along);
        foreach (float z in (System.ReadOnlySpan<float>)[-.47f, .47f]) {
            Box(bed, new(.66f, .052f, .21f), new(0, .026f, z), frame);
            Box(bed, new(.56f, .255f, .148f), new(0, .166f, z), frame);
        }
        Box(bed, new(.335f, .119f, .39f), new(-.036f, .736f, -.161f), frame);
        var axle = new Vector3(SteamEngines.CylinderAt.X, FlywheelCenter.Y, FlywheelCenter.Z);
        // The two bearings and axle ends leave the rod's entire sweep open between them.
        AxleEnd(-.41f, axle.X - CrankGap / 2);
        AxleEnd(axle.X + CrankGap / 2, .28f);

        void AxleEnd(float left, float right) {
            float middle = (left + right) / 2;
            Box(bed, new(right - left, .06f, .06f), new(middle, axle.Y, axle.Z), bright);
            float bearingX = (Mathf.Max(left, -.23f) + Mathf.Min(right, .23f)) / 2;
            float bearingWidth = Mathf.Min(right, .23f) - Mathf.Max(left, -.23f);
            Box(bed, new(bearingWidth, .228f, .14f), new(bearingX, .815f, axle.Z), frame);
        }

        cylinder = BuildCylinder();
        Root.AddChild(cylinder);
        cylinder.Position = SteamEngines.CylinderAt;
        flywheel = Pivot(Root, SteamEngines.FlywheelAt + Vector3.Up * WheelRadius);
        flywheel.Name = "Flywheel";
        Add(flywheel, lightFlywheel ? shelfWheel ??= Wheel(true) : WheelMesh, metal, Vector3.Zero, across);

        fittings = Pivot(Root, Vector3.Zero);
        Add(fittings, stack ??= Chimney(), metal, ChimneyBase);
        var brace = SteamEngines.Project.PushAt;
        Box(fittings, new(.55f, .045f, .045f), brace, bright);
        foreach (float x in (System.ReadOnlySpan<float>)[-.222f, .222f])
            Box(fittings, new(.037f, .29f, .04f), new(x, brace.Y - .137f, brace.Z + .053f), frame, new(-21, 0, 0));
        Box(fittings, new(.21f, .053f, .054f), new(0, .445f, -.794f), brass, new(0, 0, 18));
        crank = Pivot(fittings, axle);
        Box(crank, new(CrankGap, CrankRadius + .04f, .045f), Vector3.Up * (CrankRadius / 2), brass);
        crankRod = Box(fittings, new(.048f, .034f, RodLength + .024f), Vector3.Zero, bright);
        piston = Pivot(fittings, Vector3.Zero);
        Cylinder(piston, .023f, .023f, PistonLength, Vector3.Forward * (PistonLength / 2), bright, along, 5);
        TurnFlywheel(0);
    }

    /// <summary>Turns the engine under power and reports the exhaust stroke of its double-acting cylinder.</summary>
    internal bool Advance(float turns) {
        if (turns <= 0) return false;
        float next = phase + turns;
        bool exhaust = Mathf.Floor((next + .375f) * 2) != Mathf.Floor((phase + .375f) * 2);
        phase = next - Mathf.Floor(next);
        TurnFlywheel(phase * Mathf.Tau);
        return exhaust;
    }

    /// <summary>The crank shares the flywheel's axle and drives the piston along the cylinder.</summary>
    private void TurnFlywheel(float angle) {
        flywheel.Rotation = crank.Rotation = new Vector3(angle, 0, 0);
        var pin = crank.Position + (Vector3.Up * CrankRadius).Rotated(Vector3.Right, angle);
        float rise = pin.Y - crank.Position.Y;
        piston.Position = new Vector3(pin.X, crank.Position.Y, pin.Z - Mathf.Sqrt(RodLength * RodLength - rise * rise));
        crankRod.Position = (piston.Position + pin) / 2;
        crankRod.Basis = Basis.LookingAt(pin - piston.Position, Vector3.Up);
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

    // At storage scale keep the banded boiler and open wheel, leaving off the small fittings.
    internal static Node3D Piled() {
        var root = new Node3D();
        var jacket = Metal(Jacket, .52f, .39f);
        Cylinder(root, .3f, .3f, 1.5f, new(0, .445f, 0), jacket, along, 6);
        Cylinder(root, .31f, .31f, .32f, new(0, .445f, -.61f), frame, along, 6);
        Cylinder(root, .32f, .32f, .055f, new(0, .445f, -.03f), brass, along, 6);
        Cylinder(root, .09f, .08f, .7f, new(0, 1, -.582f), frame, sides: 6);
        foreach (float z in (System.ReadOnlySpan<float>)[-.47f, .47f])
            Box(root, new(.58f, .3f, .16f), new(0, .15f, z), frame);
        Box(root, new(.48f, .26f, .68f), new(0, .794f, .08f), frame);
        Cylinder(root, .16f, .16f, .42f, SteamEngines.CylinderAt + Vector3.Up * .16f, brass, along, 6);
        var wheel = BuildFlywheel(light: true);
        root.AddChild(wheel);
        wheel.Position = SteamEngines.FlywheelAt;
        return root;
    }

    private static ArrayMesh Boiler() {
        using var s = new SurfaceTool();
        s.Begin(Mesh.PrimitiveType.Triangles);
        Turn(s, Vector3.Zero, [
            (0, -.782f, ""), (.219f, -.782f, Black), (.271f, -.756f, Steel), (.296f, -.727f, Iron),
            (.296f, -.458f, Black), (.318f, -.442f, Brass), (.299f, -.39f, Iron),
            (.299f, -.053f, Jacket), (.299f, -.005f, Brass),
            (.299f, .432f, Jacket), (.306f, .441f, Steel), (.299f, .49f, Iron),
            (.299f, .702f, Jacket), (.261f, .748f, Iron), (0, .748f, Black)
        ], 9);
        return s.Commit();
    }

    private static ArrayMesh Chimney() {
        using var s = new SurfaceTool();
        s.Begin(Mesh.PrimitiveType.Triangles);
        Turn(s, Vector3.Zero, [
            (.125f, .25f, ""), (.086f, .35f, Iron), (.079f, .72f, Black),
            (.094f, .74f, Brass), (.094f, .774f, Brass), (.084f, .782f, Iron),
            (.104f, .912f, Iron), (.068f, .912f, Steel), (.066f, .831f, Black), (0, .831f, "100f10")
        ], 6);
        return s.Commit();
    }

    internal static Mesh CylinderMesh => barrel ??= CylinderCasting();
    internal static Mesh WheelMesh => wheelMesh ??= Wheel(false);

    internal static Node3D BuildCylinder() {
        var root = new Node3D();
        Add(root, CylinderMesh, metal, Vector3.Up * .16f, along);
        return root;
    }

    private static ArrayMesh CylinderCasting() {
        using var s = new SurfaceTool();
        s.Begin(Mesh.PrimitiveType.Triangles);
        Turn(s, Vector3.Zero, [
            (0, -.21f, ""), (.16f, -.21f, Steel), (.16f, -.166f, Brass), (.134f, -.166f, Iron),
            (.134f, .166f, Jacket), (.16f, .166f, Iron), (.16f, .21f, Brass),
            (.075f, .21f, Steel), (0, .21f, Black)
        ], 8);
        return s.Commit();
    }


    internal static Node3D BuildFlywheel(bool light = false) {
        var root = new Node3D();
        var axle = Pivot(root, Vector3.Up * WheelRadius);
        Add(axle, light ? shelfWheel ??= Wheel(true) : WheelMesh, metal, Vector3.Zero, across);
        return root;
    }

    internal const float WheelRadius = .32f, InnerRim = .259f;
    internal const int Spokes = 6;

    // Follow the same bowed edges on the wheel and on the six cores that leave its openings in the mold.
    internal static Vector3 SpokeEdge(int spoke, int step, int side) {
        float angle = spoke * Mathf.Tau / Spokes;
        float radius = step switch { 0 => .052f, 1 => .119f, 2 => .193f, _ => .268f };
        float offset = step switch { 1 => .043f, 2 => .045f, _ => 0 };
        return new Vector3(offset + side * .021f, 0, radius).Rotated(Vector3.Up, angle);
    }

    private static ArrayMesh Wheel(bool light) {
        using var s = new SurfaceTool();
        s.Begin(Mesh.PrimitiveType.Triangles);
        Turn(s, Vector3.Zero, [
            (WheelRadius, -.044f, ""), (WheelRadius, .044f, Steel), (InnerRim, .044f, Iron),
            (InnerRim, -.044f, Steel), (WheelRadius, -.044f, Iron)
        ], light ? 10 : 18);
        Turn(s, Vector3.Zero, [(0, -.065f, ""), (.074f, -.065f, Brass), (.074f, .065f, Iron), (0, .065f, Brass)], 6);
        var up = Vector3.Up * .023f;
        for (int i = 0; i < Spokes; i++) {
            for (int step = 0, next; step < 3; step = next) {
                next = light && step == 1 ? 3 : step + 1;
                var a = SpokeEdge(i, step, -1);
                var b = SpokeEdge(i, step, 1);
                var c = SpokeEdge(i, next, 1);
                var d = SpokeEdge(i, next, -1);
                Quad(s, a + up, b + up, c + up, d + up, Vector3.Up, Iron);
                Quad(s, a - up, b - up, c - up, d - up, Vector3.Down, Iron);
                if (light) continue;
                Quad(s, a - up, a + up, d + up, d - up, a - b, Steel);
                Quad(s, b - up, b + up, c + up, c - up, b - a, Steel);
            }
        }
        return s.Commit();
    }
}
