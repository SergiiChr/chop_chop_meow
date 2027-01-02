using Godot;

namespace ChopChopMeow;

/// <summary>Turns a stepped profile around its upright axis and colours each band separately.</summary>
internal static class MetalShape {
    internal static void Turn(SurfaceTool s, Vector3 origin, (float Radius, float Y, string Tint)[] profile, int sides) {
        Vector3 At(int ring, int i) {
            var (radius, y, _) = profile[ring];
            float angle = i * Mathf.Tau / sides;
            return origin + new Vector3(radius * Mathf.Sin(angle), y, radius * Mathf.Cos(angle));
        }
        for (int row = 1; row < profile.Length; row++) {
            var (r0, y0, _) = profile[row - 1];
            var (r1, y1, tint) = profile[row];
            for (int i = 0; i < sides; i++) {
                float angle = (i + .5f) * Mathf.Tau / sides;
                var outward = new Vector3(Mathf.Sin(angle) * (y1 - y0), r0 - r1, Mathf.Cos(angle) * (y1 - y0));
                var a = At(row - 1, i);
                var c = At(row, i + 1);
                if (r0 > 0) Face(s, a, At(row - 1, i + 1), c, outward, tint);
                if (r1 > 0) Face(s, a, c, At(row, i), outward, tint);
            }
        }
    }

    internal static void Quad(SurfaceTool s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, string tint) {
        Face(s, a, b, c, outward, tint);
        Face(s, a, c, d, outward, tint);
    }

    internal static void Face(SurfaceTool s, Vector3 a, Vector3 b, Vector3 c, Vector3 outward, string tint) {
        var normal = (c - a).Cross(b - a).Normalized();
        if (normal.Dot(outward) < 0) { (b, c) = (c, b); normal = -normal; }
        s.SetColor(new Color(tint));
        s.SetNormal(normal);
        s.AddVertex(a); s.AddVertex(b); s.AddVertex(c);
    }
}
