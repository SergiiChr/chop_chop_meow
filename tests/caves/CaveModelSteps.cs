using System;
using System.Collections.Generic;
using Godot;

internal static class CaveModelSteps {
    /// <summary>First point on the model seen looking straight into the rock, at this height and horizontal offset.</summary>
    public static float FirstRock(Vector3[] faces, Vector2 point) {
        var intersections = Intersections(faces, point, down: false);
        return intersections.Count > 0 ? intersections[0] : float.PositiveInfinity;
    }

    /// <summary>How many distinct surfaces a ray crosses at the given point in the model.</summary>
    public static int SurfacesAt(Vector3[] faces, Vector2 point, bool down) => Intersections(faces, point, down).Count;

    /// <summary>Measures the opening where a line across the tunnel at this depth and height reaches each wall.</summary>
    public static float ClearWidth(Vector3[] faces, float depth, float height, float center) {
        var across = Array.ConvertAll(faces, at => new Vector3(at.Z, at.Y, at.X));
        var hits = Intersections(across, new Vector2(depth, height), down: false);
        float left = float.NegativeInfinity, right = float.PositiveInfinity;
        foreach (float x in hits) {
            if (x < center) left = x;
            else { right = x; break; }
        }
        return right - left;
    }

    public static bool HasCaveRockParallax(Mesh mesh) {
        for (int i = 0; i < mesh.GetSurfaceCount(); i++) {
            if (mesh.SurfaceGetMaterial(i) is not StandardMaterial3D material
                || !material.HeightmapEnabled || !material.HeightmapDeepParallax
                || material.HeightmapTexture?.ResourcePath != "res://assets/models/surfaces/caverock_height.png")
                continue;
            using var arrays = mesh.SurfaceGetArrays(i);
            var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var uv = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
            var tangents = arrays[(int)Mesh.ArrayType.Tangent].AsFloat32Array();
            return uv.Length == vertices.Length && tangents.Length == 4 * vertices.Length;
        }
        return false;
    }

    private static List<float> Intersections(Vector3[] faces, Vector2 point, bool down) {
        var hits = new List<float>();
        for (int i = 0; i < faces.Length; i += 3) {
            var a = faces[i]; var b = faces[i + 1]; var c = faces[i + 2];
            var ab = Project(b - a);
            var ac = Project(c - a);
            var ap = point - Project(a);
            float area = ab.Cross(ac);
            if (Math.Abs(area) < .000001f) continue;
            float u = ap.Cross(ac) / area, v = ab.Cross(ap) / area;
            if (u < 0 || v < 0 || u + v > 1) continue;
            var intersection = a + u * (b - a) + v * (c - a);
            float depth = down ? intersection.Y : intersection.Z;
            bool known = false;
            foreach (float hit in hits) if (Math.Abs(hit - depth) < .001f) { known = true; break; }
            if (!known) hits.Add(depth);
        }
        hits.Sort();
        return hits;

        Vector2 Project(Vector3 at) => new(at.X, down ? at.Z : at.Y);
    }
}
