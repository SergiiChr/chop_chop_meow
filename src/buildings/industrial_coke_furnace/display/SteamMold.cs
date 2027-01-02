using Godot;
using static ChopChopMeow.MetalShape;
using static ChopChopMeow.SteamEngineShape;

namespace ChopChopMeow;

/// <summary>Interchangeable molds on the tipping bed. The steel runs off to the same spill lip as the beam.</summary>
internal static class SteamMold {
    private const string Sand = "be956d", Lining = "805644", Floor = "332e30", Band = "686667";
    private const float Rim = .303f, WheelFloor = .165f, CylinderFloor = .069f;
    internal const float WheelExit = 1.926f;
    internal static readonly BoxMesh Tray = new() { Size = new(.64f, .047f, .34f) };
    private static ArrayMesh? cylinder, flywheel;
    internal static ArrayMesh Cylinder => cylinder ??= Build(false);
    internal static ArrayMesh Flywheel => flywheel ??= Build(true);

    // Stop the steel at the top of the hub or cylinder barrel, the point under the tap.
    internal static float Height(bool wheel, float depth) => wheel ? WheelFloor + .13f * depth : CylinderFloor + .294f * depth;

    // Eject the cooled part, then let it slide down the inclined rim. The wheel's front edge meets the tray first.
    internal static Transform3D Pose(bool wheel, Transform3D mold, float depth, float tip) {
        float half = wheel ? .065f : .16f;
        float floor = wheel ? WheelFloor : CylinderFloor;
        float raise = Mathf.SmoothStep(.17f, .36f, tip);
        float slide = Mathf.SmoothStep(IndustrialCokeFurnace.SlideOut, .62f, tip);
        float settle = Mathf.SmoothStep(.62f, .73f, tip);
        var upright = wheel ? Basis.Identity : new Basis(Vector3.Back, Mathf.Pi / 2);
        var center = mold * (Vector3.Up * (Mathf.Lerp(floor, Rim + .003f, raise) + half * depth - IndustrialCokeFurnaceProp.MoldSurface.Y));
        float angle = Mathf.Atan2(mold.Basis.Y.Z, mold.Basis.Y.Y);
        float travel = (wheel ? WheelExit : IndustrialCokeFurnace.OutputCenter.Y) - center.Z;
        center.Z += travel * slide;
        center.Y -= travel * slide * Mathf.Tan(angle);
        angle *= 1 - settle;
        float contact = wheel ? Mathf.Max(half * Mathf.Cos(angle) + .074f * Mathf.Sin(angle), WheelRadius * Mathf.Sin(angle) + .044f * Mathf.Cos(angle)) : half;
        float rest = .014f + contact;
        if (slide > 0) center.Y = Mathf.Max(rest, Mathf.Lerp(center.Y, rest, settle));
        var basis = new Basis(Vector3.Right, angle) * Basis.FromScale(new Vector3(1, Mathf.Max(.005f, depth), 1)) * upright;
        return new Transform3D(basis, center);
    }

    private static ArrayMesh Build(bool wheel) {
        using var s = new SurfaceTool();
        s.Begin(Mesh.PrimitiveType.Triangles);
        if (wheel) WheelMold(s);
        else CylinderMold(s);
        // The central mold sits on the tipping crossbar. Excess metal can run along its right-hand channel.
        Block(s, .29f, 1.243f, -.05f, .053f, .04f, .083f, Band);
        Block(s, .37f, .995f, -.254f, .083f, .045f, .294f, Band);
        return s.Commit();
    }

    private static void CylinderMold(SurfaceTool s) {
        // Wider recesses at both ends leave the cylinder's mounting flanges.
        Block(s, -.405f, .405f, -.261f, .261f, .038f, .068f, Floor);
        foreach (int side in (System.ReadOnlySpan<int>)[-1, 1]) {
            float x = side * .314f;
            Block(s, x - .091f, x + .091f, -.261f, .261f, .068f, Rim, Sand);
            float z = side * .217f;
            Block(s, -.223f, .223f, z - .044f, z + .044f, .068f, Rim, Sand);
            Block(s, -.16f, .16f, side * .159f - .014f, side * .159f + .014f, .068f, Rim - .001f, Sand);
        }
    }

    private static void Block(SurfaceTool s, float left, float right, float back, float front, float bottom, float top, string tint) {
        Vector3 a = new(left, top, back), b = new(right, top, back), c = new(right, top, front), d = new(left, top, front);
        Quad(s, a, b, c, d, Vector3.Up, tint);
        var drop = Vector3.Down * (top - bottom);
        string edge = tint == Sand ? Lining : "454448";
        Quad(s, a, a + drop, b + drop, b, Vector3.Forward, edge);
        Quad(s, b, b + drop, c + drop, c, Vector3.Right, edge);
        Quad(s, c, c + drop, d + drop, d, Vector3.Back, edge);
        Quad(s, d, d + drop, a + drop, a, Vector3.Left, edge);
    }

    private static void WheelMold(SurfaceTool s) {
        Turn(s, Vector3.Zero, [
            (.41f, .039f, ""), (.41f, .229f, Band), (.405f, .24f, "bba183"), (.405f, Rim, Lining),
            (.331f, Rim, Sand), (.331f, .164f, Lining), (0, .164f, Floor)
        ], 18);
        // Each core follows one edge of a spoke out to the rim, then the next edge back to the hub.
        for (int i = 0; i < Spokes; i++) {
            Vector3 Edge(int spoke, int step, int side) {
                var at = SpokeEdge(spoke, step, side) + Vector3.Right.Rotated(Vector3.Up, spoke * Mathf.Tau / Spokes) * (side * .007f);
                float radius = step switch { 0 => .082f, 1 or 2 => at.Length(), _ => InnerRim - .011f };
                return at.Normalized() * radius + Vector3.Up * Rim;
            }
            Vector3[] core = [Edge(i, 0, 1), Edge(i, 1, 1), Edge(i, 2, 1), Edge(i, 3, 1),
                new Vector3(0, Rim, InnerRim - .01f).Rotated(Vector3.Up, (i + .5f) * Mathf.Tau / Spokes),
                Edge(i + 1, 3, -1), Edge(i + 1, 2, -1), Edge(i + 1, 1, -1), Edge(i + 1, 0, -1)];
            var center = (core[2] + core[6]) * .5f;
            var drop = Vector3.Down * (Rim - .164f);
            for (int j = 0; j < core.Length; j++) {
                var a = core[j];
                var b = core[(j + 1) % core.Length];
                Face(s, center, a, b, Vector3.Up, Sand);
                Quad(s, a, a + drop, b + drop, b, a + b - center * 2, Lining);
            }
        }
    }
}
