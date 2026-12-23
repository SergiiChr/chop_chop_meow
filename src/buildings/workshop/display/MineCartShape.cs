using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The original mine cart in two assemblies, measured from the bottom of its wheels.</summary>
internal sealed class MineCartShape {
    internal const string Icon = "mine_cart";
    private const float Radius = .12f;
    private static readonly Material steel = Vertex(Surface.Metal, .5f, .6f);
    private static readonly Material basePlate = Metal("343b3f", .5f, .6f);
    private static readonly Material axle = Metal("646d71", .5f, .6f);
    private static readonly Material wheel = Metal("2b2d30", .5f, .6f);
    private static ArrayMesh? hopper;
    private readonly Node3D[] axles = new Node3D[2];
    internal Node3D Root { get; }
    internal Node3D Chassis { get; }
    internal Node3D Hopper { get; }

    internal MineCartShape(Node3D? parent = null) {
        Root = new Node3D();
        parent?.AddChild(Root);
        Chassis = Pivot(Root, Vector3.Zero);
        Box(Chassis, new(.55f, .06f, .72f), new(0, .215f, 0), basePlate);
        for (int i = 0; i < axles.Length; i++) {
            float z = i == 0 ? -.28f : .28f;
            Box(Chassis, new(.45f, .065f, .08f), new(0, .1525f, z), basePlate);
            var pivot = axles[i] = Pivot(Chassis, new(0, Radius, z));
            Cylinder(pivot, .027f, .027f, .61f, Vector3.Zero, axle, new Vector3(0, 0, 90), sides: 6);
            foreach (float x in new[] { -.3f, .3f })
                Cylinder(pivot, Radius, Radius, .07f, new(x, 0, 0), wheel, new Vector3(0, 0, 90), sides: 8);
        }
        Hopper = Add(Root, hopper ??= BuildHopper(), steel, Vector3.Zero);
    }

    internal void Roll(float distance) {
        foreach (var pivot in axles) pivot.Rotation = new Vector3(distance / Radius, 0, 0);
    }

    private static ArrayMesh BuildHopper() {
        using var s = new SurfaceTool();
        s.Begin(Mesh.PrimitiveType.Triangles);
        Vector3[] Ring(float x, float z, float y) => new[] { new Vector3(-x, y, -z), new Vector3(x, y, -z), new Vector3(x, y, z), new Vector3(-x, y, z) };
        var bottom = Ring(.29f, .37f, .245f);
        var top = Ring(.39f, .48f, .635f);
        var innerBottom = Ring(.26f, .34f, .285f);
        var innerTop = Ring(.355f, .445f, .635f);
        for (int i = 0; i < 4; i++) {
            int next = (i + 1) % 4; var outward = top[i] + top[next]; outward.Y = 0;
            Quad(s, bottom[i], bottom[next], top[next], top[i], outward, "4f5a5e");
            Quad(s, innerBottom[i], innerBottom[next], innerTop[next], innerTop[i], -outward, "39464b");
            Quad(s, top[i], top[next], innerTop[next], innerTop[i], Vector3.Up, "879297");
        }
        Quad(s, bottom[0], bottom[1], bottom[2], bottom[3], Vector3.Down, "4f5a5e");
        Quad(s, innerBottom[0], innerBottom[1], innerBottom[2], innerBottom[3], Vector3.Up, "39464b");
        return s.Commit();
    }

    private static void Quad(SurfaceTool s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, string tint) {
        Triangle(s, a, b, c, outward, tint); Triangle(s, a, c, d, outward, tint);
    }

    private static void Triangle(SurfaceTool s, Vector3 a, Vector3 b, Vector3 c, Vector3 outward, string tint) {
        var normal = (c - a).Cross(b - a).Normalized();
        if (normal.Dot(outward) < 0) { (b, c) = (c, b); normal = -normal; }
        s.SetColor(new Color(tint)); s.SetNormal(normal); s.AddVertex(a); s.AddVertex(b); s.AddVertex(c);
    }
}
