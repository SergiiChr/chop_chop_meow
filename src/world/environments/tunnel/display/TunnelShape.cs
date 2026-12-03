using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Fractured rock, the dressed stone vault, and the retaining walls at each mouth.</summary>
internal static class TunnelShape {
    private static readonly Color Raw = new("66605a"), Mortar = new("524d45"), Brick = new("78777a"), Moss = new("60634d");
    private const int RingStones = 11;
    private const float WideSpring = 1.47f, NarrowSpring = 1.17f;
    private const float BedEdge = .085f;
    internal const float PortalHeight = TunnelTerrain.WideCeiling + .84f;

    internal static Mesh Bed(float from, float to, float width) {
        using var mesh = Begin();
        var earth = new Color("777064");
        for (int i = 0; i < 5; i++) {
            float left = Mathf.Lerp(-width, width, i / 5f);
            float right = Mathf.Lerp(-width, width, (i + 1) / 5f);
            Quad(mesh, At(left, BedEdge, from), At(right, BedEdge, from), At(right, BedEdge, to), At(left, BedEdge, to),
                earth.Darkened(.07f * (i % 3)));
        }
        return mesh.Commit();
    }

    internal static Mesh Shell(float from, float to, bool wide, bool lined) {
        using var mesh = Begin();
        float w = wide ? TunnelTerrain.WideHalfWidth : TunnelTerrain.NarrowHalfWidth;
        float spring = wide ? WideSpring : NarrowSpring;
        float crown = wide ? TunnelTerrain.WideCeiling : TunnelTerrain.NarrowCeiling;
        Strip(-w, -.08f, -w, spring);
        for (int i = 0; i < RingStones; i++) {
            Vector2 a = Arch(i / (float)RingStones, w, spring, crown), b = Arch((i + 1f) / RingStones, w, spring, crown);
            Strip(a.X, a.Y, b.X, b.Y);
        }
        Strip(w, spring, w, -.08f);

        if (lined) {
            int courses = Math.Max(1, (int)MathF.Ceiling((to - from) / .39f));
            for (int i = 0; i < courses; i++) {
                float a = Mathf.Lerp(from, to, i / (float)courses) + .018f, b = Mathf.Lerp(from, to, (i + 1f) / courses) - .018f;
                for (int j = 0; j < RingStones; j++) {
                    float skew = ((i + (int)from) % 2 == 0 || j == 0 || j == RingStones - 1) ? 0 : .27f;
                    float start = (j + .034f + skew) / RingStones, end = (j + .966f + skew) / RingStones;
                    if (j == RingStones - 2 && skew > 0) end = (j + .966f) / RingStones;
                    var p = Arch(start, w - .035f, spring, crown - .035f);
                    var q = Arch(end, w - .035f, spring, crown - .035f);
                    var c = Tint(Brick, i * 23 + j * 11 + (int)(from * 3));
                    Quad(mesh, At(p.X, p.Y, a), At(q.X, q.Y, a), At(q.X, q.Y, b), At(p.X, p.Y, b), c);
                }
                for (int side = -1; side <= 1; side += 2) {
                    for (int row = 0; row < 4; row++) {
                        float foot = Mathf.Lerp(0, spring, row / 4f), top = Mathf.Lerp(0, spring, (row + 1f) / 4);
                        float x = side * (w - .025f);
                        Quad(mesh, At(x, foot + .018f, a), At(x, top - .018f, a), At(x, top - .018f, b), At(x, foot + .018f, b),
                            Tint(Brick, i * 13 + row * 5 + side + (int)(from * 7)));
                    }
                }
            }
        }
        return mesh.Commit();

        void Strip(float ax, float ay, float bx, float by) {
            if (lined) {
                Quad(mesh, At(ax, ay, from), At(bx, by, from), At(bx, by, to), At(ax, ay, to), Mortar);
                return;
            }
            for (int k = 0; k < 3; k++) {
                float start = Mathf.Lerp(from, to, k / 3f), end = Mathf.Lerp(from, to, (k + 1f) / 3);
                Vector3 a = Broken(ax, ay, start), b = Broken(bx, by, start), c = Broken(bx, by, end), d = Broken(ax, ay, end);
                float roll = Mathf.Sin(ax * 4.5f + ay * 4.3f + start * 4.9f);
                var middle = (a + b + c + d) * .25f + Vector3.Up * (.08f * roll);
                Triangle(mesh, a, b, middle, Raw.Lightened(.045f + roll * .025f));
                Triangle(mesh, b, c, middle, Raw.Darkened(.025f - roll * .025f));
                Triangle(mesh, c, d, middle, Raw.Darkened(.07f + roll * .03f));
                Triangle(mesh, d, a, middle, Raw.Lightened(.035f - roll * .03f));
            }
        }
    }

    /// <summary>A split stone face across the short passage while the excavation is still in progress.</summary>
    internal static Mesh Face() {
        using var mesh = Begin();
        const int rows = 6, columns = 6;
        for (int y = 0; y < rows; y++)
            for (int x = 0; x < columns; x++) {
                var a = Point(x, y); var b = Point(x + 1, y); var c = Point(x + 1, y + 1); var d = Point(x, y + 1);
                var m = (a + b + c + d) * .25f + Vector3.Back * (.14f * Hash(x * 9 + y));
                Triangle(mesh, a, b, m, Tint(Raw, x + y * 3));
                Triangle(mesh, b, c, m, Tint(Raw, x * 2 + y * 5));
                Triangle(mesh, c, d, m, Tint(Raw, x * 3 + y * 7));
                Triangle(mesh, d, a, m, Tint(Raw, x * 5 + y * 11));
            }
        return mesh.Commit();

        static Vector3 Point(int x, int y) {
            // The face reaches into the surrounding rock so the uneven roof never leaves a slit beyond it.
            const float crown = TunnelTerrain.NarrowCeiling + .32f;
            float rise = Mathf.Lerp(-.12f, crown, y / (float)rows);
            float arch = MathF.Sqrt(Math.Max(.054f, 1 - MathF.Pow(Math.Max(0, (rise - NarrowSpring) / (crown - NarrowSpring)), 2)));
            return new Vector3((x / (float)columns * 2 - 1) * (TunnelTerrain.NarrowHalfWidth + .16f) * arch, rise,
                Hash(x * 13 + y * 7) * .16f - .036f);
        }
    }

    /// <summary>The opening ring, coursed grey retaining face, lintel courses and sloped wing walls.</summary>
    internal static Mesh Portal(float distance, bool valley, bool wide, bool lined) {
        using var mesh = Begin();
        float w = wide ? TunnelTerrain.WideHalfWidth : TunnelTerrain.NarrowHalfWidth;
        float spring = wide ? WideSpring : NarrowSpring;
        float crown = wide ? TunnelTerrain.WideCeiling : TunnelTerrain.NarrowCeiling;
        float outside = valley ? -1 : 1;
        if (!lined) {
            RawPortal(mesh, distance, outside, w, spring, crown);
            return mesh.Commit();
        }
        float face = distance + outside * .05f, back = distance - outside * .64f;
        const float rim = .43f;

        for (int side = -1; side <= 1; side += 2) {
            const int courses = 4;
            for (int j = 0; j < courses; j++) {
                float foot = j * spring / courses, top = (j + 1) * spring / courses;
                Block(new Vector2(side * w, foot), new Vector2(side * w, top),
                    new Vector2(side * (w + rim), top), new Vector2(side * (w + rim), foot), j + side * 2);
            }
        }
        for (int i = 0; i < RingStones; i++) {
            float a = i / (float)RingStones, b = (i + 1f) / RingStones;
            Block(Arch(a, w, spring, crown), Arch(b, w, spring, crown),
                Arch(b, w + rim, spring, crown + rim), Arch(a, w + rim, spring, crown + rim), i * 37);
        }
        float reach = w + 1.28f, wallTop = crown + .78f;
        for (int side = -1; side <= 1; side += 2) {
            for (int j = 0; j < 10; j++) {
                float foot = wallTop * j / 10, top = wallTop * (j + 1) / 10;
                float inner = OuterAt(foot), next = OuterAt(top);
                if (Math.Max(inner, next) >= reach) continue;
                int stones = Math.Max(1, (int)MathF.Ceiling((reach - Math.Min(inner, next)) / .51f));
                for (int k = 0; k < stones; k++) {
                    float a = k / (float)stones, b = (k + 1f) / stones;
                    Block(new Vector2(side * Mathf.Lerp(inner, reach, a), foot), new Vector2(side * Mathf.Lerp(next, reach, a), top),
                        new Vector2(side * Mathf.Lerp(next, reach, b), top), new Vector2(side * Mathf.Lerp(inner, reach, b), foot),
                        j * 31 + k * 5 + side);
                }
            }
        }
        // Solid mortar behind recessed joins at the roof, where the arch and the horizontal courses meet.
        float recess = face - outside * .13f;
        for (int i = 0; i < RingStones; i++) {
            var a = Arch(i / (float)RingStones, w, spring, crown);
            var b = Arch((i + 1f) / RingStones, w, spring, crown);
            Quad(mesh, At(a.X, a.Y, recess), At(b.X, b.Y, recess), At(b.X, wallTop, recess), At(a.X, wallTop, recess), Mortar);
        }
        for (int i = 0; i < 9; i++) {
            float left = reach * (2 * i / 9f - 1), right = reach * (2 * (i + 1f) / 9 - 1);
            Block(new Vector2(left, wallTop - .13f), new Vector2(left, wallTop + .06f),
                new Vector2(right, wallTop + .06f), new Vector2(right, wallTop - .13f), i * 5, Moss);
        }
        for (int side = -1; side <= 1; side += 2) {
            float x = side * (w + .58f);
            for (int j = 0; j < 6; j++) {
                float a = j * .43f, b = (j + 1f) * .43f, h = 1.66f - j * .21f;
                float z = distance + outside * a, end = distance + outside * b;
                Quad(mesh, At(x, 0, z), At(x, h, z), At(x, h - .21f, end), At(x, 0, end), Tint(Brick, j * 13));
                Quad(mesh, At(x, h, z), At(x + side * .28f, h, z), At(x + side * .28f, h - .21f, end),
                    At(x, h - .21f, end), Tint(Moss, j * 11));
            }
        }
        return mesh.Commit();

        float OuterAt(float y) => y >= crown + rim ? 0 : (w + rim) * MathF.Sqrt(Math.Max(0,
            1 - MathF.Pow(Math.Max(0, (y - spring) / (crown + rim - spring)), 2)));

        void Block(Vector2 a, Vector2 b, Vector2 c, Vector2 d, int seed, Color? paint = null) {
            Vector2 center = (a + b + c + d) * .25f;
            const float joint = .027f;
            var color = Tint(paint ?? Brick, seed);
            Vector2 Inset(Vector2 p) => p.MoveToward(center, joint);
            Vector3 Front(Vector2 p) => At(p.X, p.Y, face + outside * (.08f * Hash(seed)));
            Vector3 Recess(Vector2 p) => At(p.X, p.Y, face - outside * .06f);
            var aa = Front(Inset(a)); var bb = Front(Inset(b)); var cc = Front(Inset(c)); var dd = Front(Inset(d));
            Quad(mesh, aa, bb, cc, dd, color);
            Quad(mesh, Recess(a), aa, bb, Recess(b), color.Darkened(.21f));
            Quad(mesh, Recess(b), bb, cc, Recess(c), color.Darkened(.13f));
            Quad(mesh, Recess(c), cc, dd, Recess(d), color.Darkened(.11f));
            Quad(mesh, Recess(d), dd, aa, Recess(a), color.Darkened(.22f));
            Quad(mesh, Recess(a), Recess(b), Recess(c), Recess(d), Mortar);
            Quad(mesh, Recess(a), Recess(b), At(b.X, b.Y, back), At(a.X, a.Y, back), color.Darkened(.15f));
        }
    }

    private static void RawPortal(SurfaceTool mesh, float distance, float outside, float width, float spring, float crown) {
        const int edges = RingStones + 2;
        for (int i = 0; i < edges; i++) {
            Vector2 a = Opening(i), b = Opening(i + 1), c = Rim(i + 1), d = Rim(i);
            var nearA = At(a.X, a.Y, distance + outside * .1f);
            var nearB = At(b.X, b.Y, distance + outside * .1f);
            var rimC = At(c.X, c.Y, distance - outside * (.26f + .6f * Hash(i + 1)));
            var rimD = At(d.X, d.Y, distance - outside * (.26f + .6f * Hash(i)));
            var middle = (nearA + nearB + rimC + rimD) * .25f + WorldView.To3(TunnelTerrain.Inward * (outside * .19f * Hash(i)));
            Triangle(mesh, nearA, nearB, middle, Tint(Raw, i * 87));
            Triangle(mesh, nearB, rimC, middle, Tint(Raw, i * 43));
            Triangle(mesh, rimC, rimD, middle, Tint(Raw, i * 19));
            Triangle(mesh, rimD, nearA, middle, Tint(Raw, i * 27));
            Quad(mesh, rimC, At(c.X * 1.23f, c.Y + .29f, distance - outside * 2.2f),
                At(d.X * 1.23f, d.Y + .29f, distance - outside * 2.2f), rimD, Tint(Raw.Darkened(.16f), i * 91));
        }

        Vector2 Opening(int i) => i == 0 ? new(-width, -.06f) : i == edges ? new(width, -.06f)
            : Arch((i - 1f) / RingStones, width, spring, crown);

        Vector2 Rim(int i) {
            var at = Opening(i);
            float broken = .47f + Hash(i * 13) * .51f;
            return at + new Vector2(Mathf.Sign(at.X) * broken, Math.Max(0, at.Y - .6f) / crown * broken);
        }
    }

    /// <summary>Rough stone left round the overhead opening so the cut never opens a hole to the sky.</summary>
    internal static Mesh CutRock() {
        using var mesh = Begin();
        const int pieces = 38;
        var tint = new Color("45433f");
        for (int i = 0; i < pieces; i++) {
            float from = Mathf.Lerp(-1.2f, TunnelTerrain.Length + 1.4f, i / (float)pieces);
            float to = Mathf.Lerp(-1.2f, TunnelTerrain.Length + 1.4f, (i + 1f) / pieces);
            Quad(mesh, At(-1, -.08f, from), At(1, -.08f, from), At(1, -.08f, to), At(-1, -.08f, to),
                Tint(tint, i * 61));
            for (int side = -1; side <= 1; side += 2) {
                var a = At(side * .92f, -.12f, from); var b = At(side * 5.4f, -.76f, from);
                var c = At(side * 5.4f, -.76f, to); var d = At(side * .92f, -.12f, to);
                var middle = (a + b + c + d) * .25f + Vector3.Up * (.25f * Hash(i * 11 + side));
                Triangle(mesh, a, b, middle, Tint(tint, i * 7));
                Triangle(mesh, b, c, middle, Tint(tint, i * 3 + side));
                Triangle(mesh, c, d, middle, Tint(tint, i * 5));
                Triangle(mesh, d, a, middle, Tint(tint, i * 13 + side));
            }
        }
        return mesh.Commit();
    }

    internal static Mesh Apron(float mouth, float outwards) {
        using var mesh = Begin();
        var stone = new Color("847869");
        for (int i = 0; i < 5; i++) {
            float a = i / 5f, b = (i + 1f) / 5, z = mouth + outwards * a, end = mouth + outwards * b;
            float w = 1.05f + (1 - a) * .80f, next = 1.05f + (1 - b) * .80f;
            var color = Tint(stone, 17 + i * 5);
            for (int lane = 0; lane < 4; lane++) {
                float left = (lane - 2) * .5f, right = left + .5f;
                Vector3 p = At(w * left, Mathf.Lerp(BedEdge, .016f, a), z);
                Vector3 q = At(w * right, Mathf.Lerp(BedEdge, .016f, a), z);
                Vector3 r = At(next * right, Mathf.Lerp(BedEdge, .016f, b), end);
                Vector3 s = At(next * left, Mathf.Lerp(BedEdge, .016f, b), end);
                Vector3 normal = (r - p).Cross(q - p).Normalized();
                Corner(p, left, a); Corner(q, right, a); Corner(r, right, b);
                Corner(p, left, a); Corner(r, right, b); Corner(s, left, b);

                void Corner(Vector3 point, float side, float along) {
                    mesh.SetColor(new Color(color.R, color.G, color.B, (1 - Math.Abs(side) * .82f) * (1 - along)));
                    mesh.SetNormal(normal);
                    mesh.AddVertex(point);
                }
            }
        }
        return mesh.Commit();
    }

    /// <summary>The outline of the utility entrance traced onto the existing cliff before the plan is placed.</summary>
    internal static Mesh PlacementOutline(out Vector3[] trace) {
        using var mesh = Begin();
        const int pieces = 22;
        const float halfStroke = .051f;
        var points = new Vector2[pieces + 3];
        points[0] = new Vector2(-TunnelTerrain.NarrowHalfWidth, .11f);
        for (int i = 0; i <= pieces; i++)
            points[i + 1] = Arch(i / (float)pieces, TunnelTerrain.NarrowHalfWidth, NarrowSpring, TunnelTerrain.NarrowCeiling);
        points[^1] = new Vector2(TunnelTerrain.NarrowHalfWidth, .11f);
        trace = new Vector3[points.Length];
        for (int i = 0; i < points.Length; i++) trace[i] = AgainstCliff(points[i]);
        for (int i = 1; i < points.Length; i++) {
            Vector2 before = points[i - 1], next = points[i];
            var n = (next - before).Orthogonal().Normalized() * halfStroke;
            Quad(mesh, AgainstCliff(before - n), AgainstCliff(next - n), AgainstCliff(next + n), AgainstCliff(before + n), Colors.White);
            Quad(mesh, AgainstCliff(next + n), AgainstCliff(next - n), AgainstCliff(before - n), AgainstCliff(before + n), Colors.White);
        }
        return mesh.Commit();

        static Vector3 AgainstCliff(Vector2 point) {
            float outside = -2.6f, inside = 5.8f;
            for (int i = 0; i < 12; i++) {
                float middle = (outside + inside) * .5f;
                if (MountainShape.Surface(TunnelTerrain.At(middle, point.X)) >= point.Y) inside = middle;
                else outside = middle;
            }
            return At(point.X, point.Y, outside - .04f);
        }
    }

    /// <summary>The single fuse leaves the apron and follows the right wall past all of the charges.</summary>
    internal static Mesh Fuse(Vector2 tail, Vector2 first, Vector2 last) {
        using var mesh = Begin();
        var paint = new Color("c1a279");
        var face = TunnelTerrain.Side * .20f;
        var firstCap = WorldView.To3(first - face, TunnelTerrain.ChargeHeight);
        var lastCap = WorldView.To3(last - face, TunnelTerrain.ChargeHeight);
        Line(WorldView.To3(tail, BedEdge + .07f), firstCap, 12);
        Line(firstCap, lastCap, 72);
        return mesh.Commit();

        void Line(Vector3 start, Vector3 end, int pieces) {
            for (int i = 0; i < pieces; i++) {
                var a = Point(i); var b = Point(i + 1);
                var edge = WorldView.To3(TunnelTerrain.Inward * .013f + TunnelTerrain.Side * .013f) + Vector3.Up * .019f;
                Quad(mesh, a - edge, b - edge, b + edge, a + edge, paint);
                Quad(mesh, a, b, b + Vector3.Up * .026f, a + Vector3.Up * .026f, paint.Darkened(.15f));
            }

            Vector3 Point(int i) => start.Lerp(end, i / (float)pieces) + Vector3.Up * (.041f * Mathf.Sin(i * 2.2f));
        }
    }

    private static Vector2 Arch(float fraction, float width, float spring, float crown) =>
        new(-width * Mathf.Cos(fraction * Mathf.Pi), spring + (crown - spring) * Mathf.Sin(fraction * Mathf.Pi));

    private static Vector3 At(float side, float y, float distance) => WorldView.To3(TunnelTerrain.At(distance, side), y);
    private static Vector3 Broken(float x, float y, float distance) =>
        At(x * (1 + .045f * Mathf.Sin(distance * 1.7f + y * 4.1f)), y + .05f * Mathf.Sin(distance * 2.1f + x * 5.1f), distance);
    private static Color Tint(Color c, int seed) => c.Lerp(new Color("4a443b"), .38f * Hash(seed));
    private static float Hash(int seed) => Mathf.PosMod(Mathf.Sin(seed * 42.117f + .4f) * 997.321f, 1);

    private static SurfaceTool Begin() {
        var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        return mesh;
    }

    private static void Quad(SurfaceTool mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color paint) {
        Triangle(mesh, a, b, c, paint);
        Triangle(mesh, a, c, d, paint);
    }

    private static void Triangle(SurfaceTool mesh, Vector3 a, Vector3 b, Vector3 c, Color paint) {
        mesh.SetColor(paint);
        mesh.SetNormal((c - a).Cross(b - a).Normalized());
        mesh.AddVertex(a); mesh.AddVertex(b); mesh.AddVertex(c);
    }
}
