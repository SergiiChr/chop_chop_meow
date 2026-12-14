using Godot;
using static ChopChopMeow.GeologistVisit;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>A small canvas ridge tent with an open front and two upright poles.</summary>
internal static class GeologistTent {
    private const float Ridge = 1.28f;

    internal static Node3D Make() {
        var root = new Node3D();
        var canvas = Cloth("b28b50");
        var edge = Cloth("6c542f");
        var pole = Wood("624e34");
        float slope = new Vector2(TentHalfWidth, Ridge).Length();
        float pitch = Mathf.RadToDeg(Mathf.Atan2(Ridge, TentHalfWidth));
        var roof = new Vector3(slope, .025f, TentHalfLength * 2);
        Box(root, roof, new Vector3(-TentHalfWidth / 2, Ridge / 2, 0), canvas, new Vector3(0, 0, pitch));
        Box(root, roof, new Vector3(TentHalfWidth / 2, Ridge / 2, 0), canvas, new Vector3(0, 0, -pitch));
        Box(root, new Vector3(.035f, .035f, TentHalfLength * 2), new Vector3(0, Ridge, 0), edge);
        Box(root, new Vector3(TentHalfWidth * 2, .025f, TentHalfLength * 2), Vector3.Zero, edge);
        Post(root, .022f, .022f, Ridge, new Vector3(0, 0, TentHalfLength + .035f), pole, 6);
        Post(root, .022f, .022f, Ridge, new Vector3(0, 0, -TentHalfLength - .035f), pole, 6);
        using var cap = new SurfaceTool();
        cap.Begin(Mesh.PrimitiveType.Triangles);
        var left = new Vector3(-TentHalfWidth, 0, -TentHalfLength);
        var top = new Vector3(0, Ridge, -TentHalfLength);
        var right = new Vector3(TentHalfWidth, 0, -TentHalfLength);
        Side(right, left, Vector3.Forward);
        Side(left, right, Vector3.Back);
        Add(root, cap.Commit(), canvas, Vector3.Zero);
        return root;

        void Side(Vector3 first, Vector3 last, Vector3 normal) {
            cap.SetNormal(normal);
            cap.SetUV(Vector2.Zero); cap.AddVertex(first);
            cap.SetUV(new Vector2(.5f, 1)); cap.AddVertex(top);
            cap.SetUV(Vector2.Right); cap.AddVertex(last);
        }
    }
}
