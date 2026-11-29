using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>One hand-dressed stone brick with chipped corners and rough flat faces.</summary>
internal static class StoneBrickShape {
    public static readonly Vector3 Size = new(.32f, .14f, .19f);
    internal static readonly StandardMaterial3D Finish = Vertex(Surface.Stone, .94f);
    internal static readonly ArrayMesh Mesh = Build();

    public static MeshInstance3D AddBrick(Node3D parent, Vector3 at, Vector3 size, float yaw = 0) {
        var brick = Add(parent, Mesh, Finish, at, scale: size);
        brick.Rotation = new Vector3(0, yaw, 0);
        return brick;
    }

    private static ArrayMesh? masonry;

    /// <summary>Draws the same chipped outline and stone finish without the loose brick's underside and bevel strips.</summary>
    internal static void AddMasonryBrick(Node3D parent, Vector3 at, Vector3 size, float yaw = 0) {
        var brick = Add(parent, masonry ??= Build(masonry: true), Finish, at, scale: size);
        brick.Rotation = new Vector3(0, yaw, 0);
    }

    private static ArrayMesh Build(bool masonry = false) {
        Vector2[] plan = [new(-.5f, -.33f), new(-.42f, -.5f), new(.4f, -.5f), new(.5f, -.28f),
            new(.5f, .34f), new(.39f, .5f), new(-.4f, .5f), new(-.5f, .31f)];
        var mesh = new SurfaceTool();
        mesh.Begin(Godot.Mesh.PrimitiveType.Triangles);
        var baseColor = new Color("99988d");
        Vector3 Corner(int edge, float height, float inset) => new(plan[edge].X * inset, height, plan[edge].Y * inset);
        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, float light) {
            var normal = (c - a).Cross(b - a).Normalized();
            if (normal.Dot(outward) < 0) { (b, c) = (c, b); normal = -normal; }
            mesh.SetNormal(normal);
            mesh.SetColor(baseColor.Lightened(light));
            mesh.AddVertex(a); mesh.AddVertex(b); mesh.AddVertex(c);
        }
        void Side(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float light) {
            var outwards = new Vector3(a.X + b.X, 0, a.Z + b.Z);
            Face(a, b, c, outwards, light); Face(a, c, d, outwards, light);
        }
        for (int i = 0; i < plan.Length; i++) {
            int j = (i + 1) % plan.Length;
            float light = .025f * (i % 3);
            if (masonry) {
                var top = Corner(i, .5f, .88f); var next = Corner(j, .5f, .88f);
                Side(Corner(i, -.5f, 1), Corner(j, -.5f, 1), next, top, light);
                Face(Vector3.Up * .5f, top, next, Vector3.Up, .05f + light / 2);
                continue;
            }
            var a = Corner(i, -.37f, 1); var b = Corner(j, -.37f, 1);
            var c = Corner(j, .32f, .98f); var d = Corner(i, .32f, .98f);
            var floorA = Corner(i, -.5f, .91f); var floorB = Corner(j, -.5f, .91f);
            var topA = Corner(i, .5f, .88f); var topB = Corner(j, .5f, .88f);
            Side(floorA, floorB, b, a, light);
            Side(a, b, c, d, light);
            Side(d, c, topB, topA, .08f + light);
            Face(Vector3.Up * .5f, topA, topB, Vector3.Up, .05f + light / 2);
            Face(Vector3.Down * .5f, floorA, floorB, Vector3.Down, 0);
        }
        return mesh.Commit();
    }
}
