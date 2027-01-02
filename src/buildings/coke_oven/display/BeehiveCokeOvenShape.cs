using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Staggered brick courses around an open loading hatch and the treads up to it.</summary>
internal static class BeehiveCokeOvenShape {
    internal static readonly StandardMaterial3D Brick = MortaredBrick();
    internal static readonly StandardMaterial3D Soot = Flat(new Color("262022"));
    internal static readonly StandardMaterial3D Iron = Metal("75675c", .55f, .6f);
    internal static readonly StandardMaterial3D Coke = Vertex(Surface.Stone, .94f);
    internal static readonly Mesh Bed = new CylinderMesh { TopRadius = .68f, BottomRadius = .68f, Height = .025f, RadialSegments = 16, Rings = 0, CapBottom = false };
    private static ArrayMesh? masonry, coke, embers;
    internal static readonly Mesh Piece = BuildCoke(single: true);
    internal static Mesh Masonry => masonry ??= BuildMasonry();
    internal static Mesh Embers => embers ??= BuildEmbers();
    internal static Mesh CokePieces => coke ??= BuildCoke();
    private static readonly Color[] Bricks = [new("946851"), new("815344"), new("a37356"), new("92604b"), new("81584a"), new("ad815d")];
    private static readonly Color[] Stones = [new("756f64"), new("72685b"), new("867766"), new("928575")];
    private static readonly Color Mortar = new("635747");

    // One joint at the side and bottom of each brick. The material keeps the game’s stone grain at world scale.
    private static StandardMaterial3D MortaredBrick() {
        using var joint = Image.CreateEmpty(64, 32, false, Image.Format.Rgba8);
        joint.Fill(Colors.White);
        joint.FillRect(new Rect2I(0, 0, 2, 32), new Color("938a81"));
        joint.FillRect(new Rect2I(0, 0, 64, 3), new Color("a99f91"));
        joint.GenerateMipmaps();
        var material = Vertex(Surface.Stone, 1);
        material.AlbedoTexture = ImageTexture.CreateFromImage(joint);
        return material;
    }

    private static ArrayMesh BuildMasonry() {
        var s = new SurfaceTool();
        s.Begin(Mesh.PrimitiveType.Triangles);
        // The same hand-sized firebricks make progressively smaller rings towards the hatch.
        (float Radius, float Height, int Count)[] courses = [
            (1.75f, -.035f, 23), (1.731f, .151f, 44), (1.684f, .245f, 44), (1.673f, .34f, 44),
            (1.652f, .435f, 42), (1.615f, .53f, 42), (1.556f, .625f, 40), (1.466f, .72f, 38),
            (1.382f, .80f, 36), (1.295f, .88f, 34), (1.21f, .96f, 32), (1.132f, 1.04f, 30),
            (1.043f, 1.12f, 28), (.956f, 1.20f, 26), (.854f, 1.28f, 24), (.739f, 1.36f, 20),
            (.603f, 1.44f, 18), (.563f, 1.522f, 24), (.563f, BeehiveCokeOven.HatchHeight, 24),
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
                // Cut the bottom window through the courses between its stone jambs.
                if (row is >= 1 and <= 6 && !BesideWindow(ref start, ref end)) continue;
                int seed = row * 31 + i;
                float relief = (row == 0 ? .014f : .006f) * Mathf.Sin(seed * 13.74f);
                var color = colors[(i * 7 + row * 3 + i / 4) % colors.Length];
                float soot = Mathf.Max(0, row - 13) * .108f;
                color = color.Darkened(soot + .06f * Mathf.Sin(seed * 5.9f));
                BrickFace(s, Polar(radius + relief, height, start), Polar(radius + relief, height, end),
                    Polar(next + relief, top, end), Polar(next + relief, top, start), color);
                if (crown) BrickFace(s, Polar(next + relief, top, start), Polar(next + relief, top, end),
                    Polar(.469f, top, end), Polar(.469f, top, start), color.Darkened(.2f));
            }
        }
        // The mortar behind the brick faces closes the seams between rings with different brick counts.
        s.SetUV(Vector2.One * .5f);
        for (int row = 0; row < courses.Length - 1;) {
            var (radius, height, _) = courses[row];
            // Follow each course where the slope turns sharply into the upright rim.
            row += row < courses.Length - 4 ? 3 : 1;
            var (next, top, _) = courses[row];
            for (int i = 0; i < 16; i++) {
                float a = i * Mathf.Tau / 16, b = (i + 1) * Mathf.Tau / 16;
                if (height < .625f && !BesideWindow(ref a, ref b)) continue;
                Quad(s, Polar(radius - .026f, height, a), Polar(radius - .026f, height, b),
                    Polar(next - .026f, top, b), Polar(next - .026f, top, a), Polar(1, 0, (a + b) / 2), Mortar);
            }
        }
        // The blackened throat widens into the chamber under the dome.
        for (int i = 0; i < 24; i++) {
            float a = i * Mathf.Tau / 24, b = (i + 1) * Mathf.Tau / 24;
            var inward = -Polar(1, 0, (a + b) / 2);
            Quad(s, Polar(.469f, 1.46f, a), Polar(.469f, 1.46f, b), Polar(.469f, BeehiveCokeOven.HatchHeight, b),
                Polar(.469f, BeehiveCokeOven.HatchHeight, a), inward, new Color("382e28"));
            Quad(s, Polar(1.45f, .2f, a), Polar(1.45f, .2f, b), Polar(.469f, 1.46f, b), Polar(.469f, 1.46f, a),
                inward, new Color("261e19"));
        }
        DoorArch(s);
        return s.Commit();
    }

    private static bool BesideWindow(ref float start, ref float end) {
        const float edge = .274f;
        float middle = Mathf.Round((start + end) / (2 * Mathf.Tau)) * Mathf.Tau;
        if (end <= middle - edge || start >= middle + edge) return true;
        if (start < middle - edge) end = middle - edge;
        else if (end > middle + edge) start = middle + edge;
        else return false;
        return true;
    }

    private static void BrickFace(SurfaceTool s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color) {
        s.SetColor(color);
        s.SetNormal((d - a).Cross(b - a).Normalized());
        s.SetUV(Vector2.Zero); s.AddVertex(a);
        s.SetUV(Vector2.Right); s.AddVertex(b);
        s.SetUV(Vector2.One); s.AddVertex(c);
        s.SetUV(Vector2.Zero); s.AddVertex(a);
        s.SetUV(Vector2.One); s.AddVertex(c);
        s.SetUV(Vector2.Down); s.AddVertex(d);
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
            var back = Vector3.Left * .76f;
            Quad(s, lo, hi, right, left, Vector3.Right, color);
            Quad(s, left, right, right + back, left + back, Vector3.Up, color.Darkened(.1f));
            Quad(s, lo, hi, hi + back, lo + back, Vector3.Down, Mortar);
            Quad(s, left, lo, lo + back, left + back, Vector3.Forward, Mortar);
            Quad(s, right, hi, hi + back, right + back, Vector3.Back, Mortar);
        }
        static Vector3 Arch(float radius, float a) => new(1.855f, .321f + 1.5f * radius * Mathf.Cos(a), 1.5f * radius * Mathf.Sin(a));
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

    private static ArrayMesh BuildCoke(bool single = false) {
        var s = new SurfaceTool(); s.Begin(Mesh.PrimitiveType.Triangles);
        Vector3[] centers = [new(-.09f, .055f, .04f), new(.067f, .061f, .055f), new(.01f, .067f, -.078f)];
        Color[] shades = [new("56555a"), new("38363b"), new("686565"), new("49474a"), new("302e32")];
        for (int lump = 0; lump < (single ? 1 : centers.Length); lump++) {
            var center = single ? Vector3.Zero : centers[lump];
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
