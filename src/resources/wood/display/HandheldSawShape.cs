using System.Collections.Generic;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>A closed wooden grip and a tapered steel blade with its teeth below the cut.</summary>
internal static class HandheldSawShape {
    internal const float ToothLine = -.105f;
    private const float HalfSteel = .007f;
    private static ArrayMesh? blade;

    internal static Node3D Build() {
        var saw = new Node3D();
        Add(saw, blade ??= Blade(), Metal("bfcbd0", .52f, .56f), Vector3.Zero);
        var grip = Wood("884e2a");
        Box(saw, new Vector3(.066f, .15f, .05f), Vector3.Zero, grip, new Vector3(-14, 0, 0));
        Box(saw, new Vector3(.05f, .039f, .166f), new Vector3(0, .078f, .053f), grip);
        Box(saw, new Vector3(.05f, .038f, .14f), new Vector3(0, -.067f, .078f), grip);
        Box(saw, new Vector3(.05f, .13f, .055f), new Vector3(0, .012f, .132f), grip, new Vector3(10, 0, 0));
        return saw;
    }

    private static ArrayMesh Blade() {
        const float heel = .14f, tip = .8f;
        const int teeth = 22;
        var profile = new List<Vector2> { new(heel, ToothLine) };
        for (int i = 0; i < teeth; i++) {
            float pitch = (tip - heel) / teeth;
            profile.Add(new(heel + (i + .77f) * pitch, ToothLine - .014f));
            profile.Add(new(heel + (i + 1) * pitch, ToothLine));
        }
        profile.Add(new(tip + .013f, -.045f));
        profile.Add(new(heel, .064f));
        var outline = profile.ToArray();
        var indices = Geometry2D.TriangulatePolygon(outline);
        var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < indices.Length; i += 3) {
            int a = indices[i], b = indices[i + 1], c = indices[i + 2];
            Triangle(a, b, c, HalfSteel, HalfSteel, HalfSteel);
            Triangle(c, b, a, -HalfSteel, -HalfSteel, -HalfSteel);
        }
        for (int i = 0; i < outline.Length; i++) {
            int next = (i + 1) % outline.Length;
            Triangle(i, next, next, -HalfSteel, -HalfSteel, HalfSteel);
            Triangle(i, next, i, -HalfSteel, HalfSteel, HalfSteel);
        }
        surface.GenerateNormals();
        return surface.Commit();

        void Triangle(int a, int b, int c, float x, float y, float z) {
            Vertex(a, x); Vertex(b, y); Vertex(c, z);
        }
        void Vertex(int i, float x) => surface.AddVertex(new Vector3(x, outline[i].Y, outline[i].X));
    }
}
