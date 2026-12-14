using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Staggered brick courses around an open loading hatch and the treads up to it.</summary>
internal static class BeehiveCokeOvenShape {
    internal static readonly StandardMaterial3D Brick = Vertex(Surface.Stone, 1);
    internal static readonly StandardMaterial3D Soot = Flat(new Color("262022"));
    internal static readonly StandardMaterial3D Iron = Metal("4c4746", .55f, .6f);
    internal static readonly StandardMaterial3D Ember = new() {
        AlbedoColor = new Color("fd651b"),
        EmissionEnabled = true,
        Emission = new Color("ee3107"),
        EmissionEnergyMultiplier = 1.25f,
    };
    internal static readonly StandardMaterial3D Coke = Vertex(Surface.Stone, .94f);
    internal static readonly Mesh Bed = new CylinderMesh { TopRadius = .39f, BottomRadius = .39f, Height = .025f, RadialSegments = 16, Rings = 0 };
    private static ArrayMesh? masonry, coke;
    internal static Mesh Masonry => masonry ??= BuildMasonry();
    internal static Mesh CokePieces => coke ??= BuildCoke();
    private static readonly Color[] Bricks = [new("a96144"), new("8d4132"), new("ae684c"), new("994f3a"), new("b87457")];
    private static readonly Color Mortar = new("4f3931");

    private static ArrayMesh BuildMasonry() {
        (float R, float Y, int Bricks)[] courses = [
            (1.05f, .02f, 20), (1.06f, .18f, 20), (1.01f, .34f, 18),
            (.93f, .49f, 20), (.82f, .64f, 18), (.69f, .77f, 16),
            (.54f, .89f, 14), (.54f, BeehiveCokeOven.HatchHeight, 14),
        ];
        var s = new SurfaceTool(); s.Begin(Mesh.PrimitiveType.Triangles);
        for (int layer = 0; layer < courses.Length - 1; layer++) {
            var (baseRadius, baseY, count) = courses[layer];
            var (topRadius, topY, _) = courses[layer + 1];
            float span = Mathf.Tau / count;
            for (int brick = 0; brick < count; brick++) {
                float start = span * (brick + (layer % 2) * .5f);
                float end = start + span;
                Wedge(s, baseRadius - .027f, baseY, topRadius - .027f, topY, start, end, .055f, Mortar);
                float gap = .008f / baseRadius;
                Wedge(s, baseRadius, baseY + .007f, topRadius, topY - .007f, start + gap, end - gap,
                    layer == courses.Length - 2 ? .07f : .049f, Bricks[(brick * 7 + layer * 3) % Bricks.Length]);
            }
        }
        // The inner wall stays open all the way to a recessed bed.
        for (int i = 0; i < 24; i++) {
            float a = Mathf.Tau * i / 24, b = Mathf.Tau * (i + 1) / 24;
            Quad(s, Polar(.469f, .43f, a), Polar(.469f, .43f, b), Polar(.469f, BeehiveCokeOven.HatchHeight, b),
                Polar(.469f, BeehiveCokeOven.HatchHeight, a), -Polar(1, 0, (a + b) / 2), new Color("392722"));
        }
        return s.Commit();
    }

    private static void Wedge(SurfaceTool s, float r0, float y0, float r1, float y1, float a, float b, float depth, Color color) {
        Vector3 lo = Polar(r0, y0, a), hi = Polar(r0, y0, b);
        Vector3 topLo = Polar(r1, y1, a), topHi = Polar(r1, y1, b);
        Vector3 inTopLo = Polar(r1 - depth, y1, a), inTopHi = Polar(r1 - depth, y1, b);
        Quad(s, lo, hi, topHi, topLo, Polar(1, 0, (a + b) / 2), color);
        Quad(s, topLo, topHi, inTopHi, inTopLo, Vector3.Up, color.Lightened(.09f));
        Quad(s, lo, topLo, inTopLo, Polar(r0 - depth, y0, a), Polar(1, 0, a - Mathf.Pi / 2), color.Darkened(.19f));
        Quad(s, hi, topHi, inTopHi, Polar(r0 - depth, y0, b), Polar(1, 0, b + Mathf.Pi / 2), color.Darkened(.19f));
    }

    private static ArrayMesh BuildCoke() {
        var s = new SurfaceTool(); s.Begin(Mesh.PrimitiveType.Triangles);
        Vector3[] centers = [new(-.09f, .055f, .04f), new(.067f, .061f, .055f), new(.01f, .067f, -.078f)];
        Color[] shades = [new("56555a"), new("38363b"), new("686565"), new("49474a"), new("302e32")];
        for (int lump = 0; lump < centers.Length; lump++) {
            var center = centers[lump];
            for (int i = 0; i < 7; i++) {
                float a = i * Mathf.Tau / 7 + lump, b = (i + 1) * Mathf.Tau / 7 + lump;
                Vector3 lo = center + Polar(.07f, -.04f, a), hi = center + Polar(.07f, -.04f, b);
                Vector3 topLo = center + Polar(.051f, .041f + .01f * Mathf.Sin(i * 2), a);
                Vector3 topHi = center + Polar(.051f, .041f + .01f * Mathf.Sin((i + 1) % 7 * 2), b);
                Quad(s, lo, hi, topHi, topLo, Polar(1, 0, (a + b) / 2), shades[(i + lump) % shades.Length]);
                Face(s, topLo, topHi, center + Vector3.Up * .062f, Vector3.Up, shades[(i * 2 + lump) % shades.Length]);
            }
        }
        return s.Commit();
    }

    private static Vector3 Polar(float r, float y, float angle) => new(r * Mathf.Cos(angle), y, r * Mathf.Sin(angle));

    private static void Quad(SurfaceTool s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Color color) {
        Face(s, a, b, c, outward, color);
        Face(s, a, c, d, outward, color);
    }

    private static void Face(SurfaceTool s, Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Color color) {
        var normal = (c - a).Cross(b - a).Normalized();
        if (normal.Dot(outward) < 0) { (b, c) = (c, b); normal = -normal; }
        s.SetColor(color); s.SetNormal(normal);
        s.AddVertex(a); s.AddVertex(b); s.AddVertex(c);
    }
}
