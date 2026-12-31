using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Staggered brick courses around an open loading hatch and the treads up to it.</summary>
internal static class BeehiveCokeOvenShape {
    internal static readonly StandardMaterial3D Brick = Vertex(Surface.Stone, 1);
    internal static readonly StandardMaterial3D Soot = Flat(new Color("262022"));
    internal static readonly StandardMaterial3D Iron = Metal("75675c", .55f, .6f);
    internal static readonly StandardMaterial3D Coke = Vertex(Surface.Stone, .94f);
    internal static readonly Mesh Bed = new CylinderMesh { TopRadius = .68f, BottomRadius = .68f, Height = .025f, RadialSegments = 16, Rings = 0, CapBottom = false };
    private static ArrayMesh? masonry, coke, embers;
    internal static Mesh Masonry => masonry ??= BuildMasonry();
    internal static Mesh Embers => embers ??= BuildEmbers();
    internal static Mesh CokePieces => coke ??= BuildCoke();
    private static readonly Color[] Bricks = [new("946851"), new("815344"), new("a37356"), new("92604b"), new("81584a"), new("ad815d")];
    private static readonly Color[] Stones = [new("756f64"), new("72685b"), new("867766"), new("928575")];
    private static readonly Color Mortar = new("635747");

    private static ArrayMesh BuildMasonry() {
        var s = new SurfaceTool();
        s.Begin(Mesh.PrimitiveType.Triangles);
        // A rough stone footing, then short horizontal beds of firebrick corbelled in towards the hatch.
        (float Radius, float Height, int Count)[] courses = [
            (1.09f, -.035f, 17), (1.079f, .128f, 28), (1.024f, .221f, 28), (1.02f, .313f, 28),
            (1.003f, .405f, 28), (.97f, .497f, 26), (.921f, .582f, 26), (.855f, .658f, 24),
            (.778f, .727f, 22), (.691f, .787f, 20), (.601f, .839f, 18), (.563f, .902f, 24),
            (.563f, BeehiveCokeOven.HatchHeight, 24),
        ];
        for (int row = 0; row < courses.Length - 1; row++) {
            var (radius, height, count) = courses[row];
            var (next, top, _) = courses[row + 1];
            bool crown = row == courses.Length - 2;
            float span = Mathf.Tau / count;
            float offset = (row % 2) * .5f + .038f * row;
            var colors = row == 0 ? Stones : Bricks;
            for (int i = 0; i < count; i++) {
                float start = (i + offset) * span;
                float end = (i + offset + 1) * span;
                float joint = end - .009f / radius;
                var normal = Polar(1, 0, (start + end) * .5f);
                // Offset the ends of adjacent bricks by a few millimetres, keeping each course level.
                int seed = row * 31 + i;
                float relief = (row == 0 ? .014f : .006f) * Mathf.Sin(seed * 13.74f);
                var color = colors[(i * 7 + row * 3 + i / 4) % colors.Length];
                float soot = row < 8 ? 0 : (row - 7) * .108f;
                color = color.Darkened(soot + .06f * Mathf.Sin(seed * 5.9f));
                var a = Polar(radius + relief, height, start);
                var b = Polar(radius + relief, height, joint);
                var c = Polar(next + relief, top - .009f, joint);
                var d = Polar(next + relief, top - .009f, start);
                Quad(s, a, b, c, d, normal, color);
                Quad(s, d, c, Polar(next, top, end), Polar(next, top, start), Vector3.Up + normal, Mortar.Darkened(soot));
                if (!crown) continue;
                Quad(s, Polar(next, top, start), Polar(next, top, joint), Polar(.469f, top, joint), Polar(.469f, top, start),
                    Vector3.Up, color.Darkened(.18f));
                Quad(s, Polar(next, top, joint), Polar(next, top, end), Polar(.469f, top, end), Polar(.469f, top, joint),
                    Vector3.Up, new Color("302924"));
            }
        }
        // Recessed mortar fills the vertical joints between the uneven brick faces.
        for (int row = 0; row < courses.Length - 1; row += 2) {
            var (radius, height, _) = courses[row];
            var (next, top, _) = courses[row + 2];
            for (int i = 0; i < 24; i++) {
                float a = i * Mathf.Tau / 24, b = (i + 1) * Mathf.Tau / 24;
                Quad(s, Polar(radius - .022f, height, a), Polar(radius - .022f, height, b),
                    Polar(next - .022f, top, b), Polar(next - .022f, top, a), Polar(1, 0, (a + b) / 2), Mortar);
            }
        }
        // The blackened throat widens into the chamber under the dome.
        for (int i = 0; i < 24; i++) {
            float a = i * Mathf.Tau / 24, b = (i + 1) * Mathf.Tau / 24;
            var inward = -Polar(1, 0, (a + b) / 2);
            Quad(s, Polar(.469f, .86f, a), Polar(.469f, .86f, b), Polar(.469f, BeehiveCokeOven.HatchHeight, b),
                Polar(.469f, BeehiveCokeOven.HatchHeight, a), inward, new Color("382e28"));
            Quad(s, Polar(.66f, .42f, a), Polar(.66f, .42f, b), Polar(.469f, .86f, b), Polar(.469f, .86f, a),
                inward, new Color("261e19"));
        }
        DoorArch(s);
        return s.Commit();
    }

    private static void DoorArch(SurfaceTool s) {
        // Each stone bears against the next from one jamb to the other, with the keystone at the top.
        const int stones = 9;
        const float span = 1.06f;
        for (int i = 0; i < stones; i++) {
            float a = -span + i * 2 * span / stones, b = -span + (i + 1) * 2 * span / stones - .013f;
            var color = Stones[i % Stones.Length];
            var lo = Arch(.314f, a);
            var hi = Arch(.314f, b);
            var left = Arch(.462f, a);
            var right = Arch(.462f, b);
            var back = Vector3.Left * .4f;
            Quad(s, lo, hi, right, left, Vector3.Right, color);
            Quad(s, left, right, right + back, left + back, Vector3.Up, color.Darkened(.1f));
            Quad(s, lo, hi, hi + back, lo + back, Vector3.Down, Mortar);
            Quad(s, left, lo, lo + back, left + back, Vector3.Forward, Mortar);
            Quad(s, right, hi, hi + back, right + back, Vector3.Back, Mortar);
        }
        static Vector3 Arch(float radius, float a) => new(1.15f, .214f + radius * Mathf.Cos(a), radius * Mathf.Sin(a));
    }

    /// <summary>Low mounds of dark crust on a bed of glowing embers, with heat showing in the cracks.</summary>
    private static ArrayMesh BuildEmbers() {
        var s = new SurfaceTool();
        s.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < 24; i++)
            Face(s, Vector3.Zero, Polar(.68f, 0, i * Mathf.Tau / 24), Polar(.68f, 0, (i + 1) * Mathf.Tau / 24), Vector3.Up, new Color("d65019"));

        // Stagger the rows and break up the outlines so neighbouring pieces leave narrow, uneven seams.
        Color[] crust = [new("48231c"), new("71301e"), new("542820"), new("99401f"), new("371f1b")];
        for (int row = -3; row <= 3; row++) {
            for (int col = -3; col <= 3; col++) {
                var center = new Vector3((col + .5f * (row % 2)) * .181f, .001f, row * .157f);
                if (center.LengthSquared() > .58f * .58f) continue;
                int seed = (row + 3) * 7 + col + 3;
                var peak = center + new Vector3(.028f * Mathf.Cos(seed * 5), .036f + .019f * Mathf.Sin(seed), .023f * Mathf.Sin(seed * 1.4f));
                var color = crust[(seed + seed / 4) % crust.Length];
                for (int i = 0; i < 6; i++) {
                    var shade = color.Darkened(.16f * Mathf.Cos(seed + i * 1.7f));
                    Face(s, peak, Edge(i), Edge((i + 1) % 6), Vector3.Up, shade);
                }
                Vector3 Edge(int corner) => center + Polar(.102f + .009f * Mathf.Sin(seed * 5 + corner * 3.7f), 0, (corner + .5f) * Mathf.Pi / 3);
            }
        }
        return s.Commit();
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
