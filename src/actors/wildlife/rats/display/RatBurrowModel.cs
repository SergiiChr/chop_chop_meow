using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Earth scraped around a low entrance, with a shaded throat below the rim.</summary>
internal static class RatBurrowModel {
    public static readonly Vector3 Mouth = new(0, .029f, .045f);
    private static readonly Material Soil = Mat("69503a", .99f), Entrance = Mat("251c18");
    private static ArrayMesh? earth;
    private const int Segments = 14;

    public static Node3D Build() {
        var root = new Node3D();
        Add(root, earth ??= Earth(), Soil, Vector3.Zero);
        var dark = Cylinder(root, .1f, .1f, .012f, Mouth, Entrance, new Vector3(9, 0, 0), sides: Segments);
        dark.Scale = new Vector3(1.84f, 1, 1.28f);
        return root;
    }

    private static ArrayMesh Earth() {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        for (int ring = 0; ring < 3; ring++)
            for (int i = 0; i < Segments; i++) {
                Vector3 inner = Point(ring, i), innerNext = Point(ring, i + 1);
                Vector3 outer = Point(ring + 1, i), outerNext = Point(ring + 1, i + 1);
                mesh.AddVertex(inner); mesh.AddVertex(outer); mesh.AddVertex(outerNext);
                mesh.AddVertex(inner); mesh.AddVertex(outerNext); mesh.AddVertex(innerNext);
            }
        mesh.GenerateNormals();
        return mesh.Commit();
    }

    private static Vector3 Point(int ring, int segment) {
        float angle = (segment % Segments) * MathF.Tau / Segments;
        float side = MathF.Cos(angle), front = MathF.Sin(angle);
        float rough = 1 + .12f * MathF.Sin(5 * angle) + .08f * MathF.Cos(3 * angle);
        return ring switch {
            0 => new(.172f * side, .04f - .019f * front, .045f + front * .12f),
            1 => new(.223f * side * rough, .105f - .052f * front, front * .20f),
            2 => new(.306f * side * rough, .083f - .046f * front, -.038f + front * .29f),
            _ => new(.42f * side * rough, -.03f, -.084f + front * .36f)
        };
    }
}
