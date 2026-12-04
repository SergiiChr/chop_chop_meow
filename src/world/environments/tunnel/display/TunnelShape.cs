using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Fractured rock, the dressed stone vault, and the retaining walls at each mouth.</summary>
internal static class TunnelShape {
    private static readonly Color Raw = new("66605a"), Mortar = new("524d45"), Brick = new("78777a"), Moss = new("60634d");
    private const int RingStones = 11, RockRows = 6;
    private const float WideSpring = 1.47f, NarrowSpring = 1.17f;
    private const float BedEdge = .085f;
    internal const float PortalHeight = TunnelTerrain.WideCeiling + .84f;

    internal static Mesh Bed(float from, float to, float width) {
        using var mesh = Begin();
        const int lanes = 8;
        for (int row = 0; row < RockRows; row++) {
            for (int lane = 0; lane < lanes; lane++) {
                var a = Point(lane, row); var b = Point(lane + 1, row);
                var c = Point(lane + 1, row + 1); var d = Point(lane, row + 1);
                if ((row + lane) % 2 == 0) Quad(mesh, d, c, b, a, Raw);
                else Quad(mesh, c, b, a, d, Raw);
            }
        }
        return mesh.Commit();

        Vector3 Point(int lane, int row) {
            float along = Mathf.Lerp(from, to, row / (float)RockRows);
            float side = (lane * 2f / lanes - 1) * width;
            if (lane == 0 || lane == lanes) return At(side, BedHeight(side, width, along), along);
            side += .09f * CaveNoise.Line(along * 3, lane);
            if (row > 0 && row < RockRows) along += .10f * CaveNoise.Ground(side * 3, along * 3, 61);
            return At(side, BedHeight(side, width, along), along);
        }
    }

    private static float BedHeight(float side, float width, float along) {
        float edge = Mathf.SmoothStep(width * .5f, width, Math.Abs(side));
        float height = .029f * CaveNoise.Ground(side * 2.3f, along * 2.3f, 11)
            + edge * (.09f + .08f * CaveNoise.Ground(side * 2, along * 2, 12));
        float apron = Mathf.SmoothStep(0, .7f, Math.Min(along, TunnelTerrain.Length - along));
        return Mathf.Lerp(BedEdge, .035f + height, apron);
    }

    internal static Mesh Shell(float from, float to, bool wide, bool lined) {
        using var mesh = Begin();
        float w = wide ? TunnelTerrain.WideHalfWidth : TunnelTerrain.NarrowHalfWidth;
        float spring = wide ? WideSpring : NarrowSpring;
        float crown = wide ? TunnelTerrain.WideCeiling : TunnelTerrain.NarrowCeiling;
        Wall(-w, lined ? -.10f : 0, spring);
        for (int i = 0; i < RingStones; i++) {
            Vector2 a = Arch(i / (float)RingStones, w, spring, crown), b = Arch((i + 1f) / RingStones, w, spring, crown);
            Strip(a.X, a.Y, b.X, b.Y);
        }
        Wall(w, spring, lined ? -.10f : 0);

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

        void Wall(float x, float low, float high) {
            int rows = lined ? 1 : 4;
            for (int j = 0; j < rows; j++)
                Strip(x, Mathf.Lerp(low, high, j / (float)rows), x, Mathf.Lerp(low, high, (j + 1f) / rows));
        }

        void Strip(float ax, float ay, float bx, float by) {
            if (lined) {
                Quad(mesh, At(ax, ay, from), At(bx, by, from), At(bx, by, to), At(ax, ay, to), Mortar);
                return;
            }
            for (int k = 0; k < RockRows; k++) {
                var a = RockPoint(ax, ay, k); var b = RockPoint(bx, by, k);
                var c = RockPoint(bx, by, k + 1); var d = RockPoint(ax, ay, k + 1);
                if ((k + Mathf.RoundToInt(ay * 5)) % 2 == 0) Quad(mesh, a, b, c, d, Raw);
                else Quad(mesh, b, c, d, a, Raw);
            }

            Vector3 RockPoint(float side, float height, int ring) {
                float along = Mathf.Lerp(from, to, ring / (float)RockRows);
                if (height == 0) return At(side, BedHeight(side, w, along), along);
                float band = height + side * .35f;
                if (ring > 0 && ring < RockRows) along += .11f * CaveNoise.Ground(along * 3, band * 3, 43);
                float chip = CaveNoise.Ground(along * 2.8f, band * 2.8f, 47);
                float seam = CaveNoise.Ground(along * 1.2f, band * 4.1f, 53);
                float relief = .12f * chip + .12f * seam;
                // The right wall meets the charge collars at shoulder height.
                if (!wide && side > 0) relief *= Mathf.SmoothStep(.15f, .52f, Math.Abs(height - TunnelTerrain.ChargeHeight));
                float y = height + .095f * CaveNoise.Ground(along * 2.1f, band * 2.7f, 59);
                return At(side + side / w * relief, y, along);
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
                var m = (a + b + c + d) * .25f;
                m.Z = FaceDepth(m.X, m.Y);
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
            float side = (x / (float)columns * 2 - 1) * (TunnelTerrain.NarrowHalfWidth + .19f) * arch;
            return new Vector3(side, rise, FaceDepth(side, rise));
        }
    }

    /// <summary>The foot of the working face projects into the passage below the fractured rock at pick height.</summary>
    internal static float FaceDepth(float across, float height) {
        float depth = Mathf.Clamp((height - 1.03f) * .62f, -.65f, .48f)
            + .105f * CaveNoise.Ground(across * 3.4f, height * 3.1f, 79);
        float edge = Mathf.SmoothStep(.78f, TunnelTerrain.NarrowHalfWidth, Math.Abs(across));
        edge = Math.Max(edge, Mathf.SmoothStep(1.65f, TunnelTerrain.NarrowCeiling, height));
        return Mathf.Lerp(depth, Math.Min(-.06f, depth), edge);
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
            if (paint.HasValue)
                Quad(mesh, Recess(b), Recess(c), At(c.X, c.Y, back), At(b.X, b.Y, back), color);
        }
    }

    private static void RawPortal(SurfaceTool mesh, float distance, float outside, float width, float spring, float crown) {
        const int edges = RingStones + 2;
        for (int i = 0; i < edges; i++) {
            var a = Opening(i); var b = Opening(i + 1);
            var nearA = Lip(i, a); var nearB = Lip(i + 1, b);
            var rimA = Bank(i, a); var rimB = Bank(i + 1, b);
            Quad(mesh, rimA, rimB, nearB, nearA, Raw);
            // The short exposed return joins the cut rock to the bore, even on a sloping face.
            var backA = At(a.X, a.Y, distance - outside * 2.4f);
            var backB = At(b.X, b.Y, distance - outside * 2.4f);
            Quad(mesh, nearA, nearB, backB, backA, Raw);
        }

        Vector2 Opening(int i) => i == 0 ? new(-width, -.06f) : i == edges ? new(width, -.06f)
            : Arch((i - 1f) / RingStones, width, spring, crown);

        Vector3 Lip(int i, Vector2 at) {
            var p = at * (.96f + .025f * Hash(i * 31));
            return OnCliff(distance, outside, p, .03f + .07f * Hash(i * 19));
        }

        Vector3 Bank(int i, Vector2 at) {
            float reach = .36f + .19f * Hash(i * 13);
            var edge = at + new Vector2(Mathf.Sign(at.X) * reach, Math.Max(0, at.Y - .6f) / crown * reach);
            return OnCliff(distance, outside, edge, -.14f);
        }
    }

    /// <summary>Fits a point on the opening to the surface of its cliff, with a small offset along the passage.</summary>
    private static Vector3 OnCliff(float distance, float outside, Vector2 p, float projection) {
        // At foot level, find the cliff rising above the soil on the approach.
        float heightOnCliff = Math.Max(.42f, p.Y);
        float front = -4, back = 6;
        for (int i = 0; i < 12; i++) {
            float depth = (front + back) * .5f;
            var at = TunnelTerrain.At(distance - outside * depth, p.X);
            float height = outside < 0 ? MountainShape.Surface(at) : BadlandsTerrain.Height(at);
            if (height >= heightOnCliff) back = depth;
            else front = depth;
        }
        return At(p.X, p.Y, distance + outside * (projection - front));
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

    internal static Mesh Daylight(bool wide) {
        const int sides = 16;
        using var mesh = Begin();
        float width = wide ? TunnelTerrain.WideHalfWidth : TunnelTerrain.NarrowHalfWidth;
        float spring = wide ? WideSpring : NarrowSpring;
        float crown = wide ? TunnelTerrain.WideCeiling : TunnelTerrain.NarrowCeiling;
        for (int i = 0; i <= sides + 2; i++) {
            var a = Edge(i); var b = Edge((i + 1) % (sides + 3));
            var center = new Vector2(0, 1.15f);
            Add(a, 0); Add(b, 0); Add(center, 1);
        }
        return mesh.Commit();

        Vector2 Edge(int i) => i == 0 ? new Vector2(-width, -.03f) : i == sides + 2 ? new Vector2(width, -.03f)
            : Arch((i - 1f) / sides, width, spring, crown);

        void Add(Vector2 at, float center) {
            mesh.SetUV(at);
            mesh.SetUV2(new Vector2(center, 0));
            mesh.AddVertex(new Vector3(at.X, at.Y, 0));
        }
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

        static Vector3 AgainstCliff(Vector2 point) => OnCliff(0, -1, point, .04f);
    }

    internal static bool InOpening(float across, float y, bool wide) {
        float width = wide ? TunnelTerrain.WideHalfWidth : TunnelTerrain.NarrowHalfWidth;
        float spring = wide ? WideSpring : NarrowSpring;
        float crown = wide ? TunnelTerrain.WideCeiling : TunnelTerrain.NarrowCeiling;
        float rise = Math.Max(0, y - spring) / (crown - spring);
        return y >= 0 && across * across / (width * width) + rise * rise <= 1;
    }

    private static Vector2 Arch(float fraction, float width, float spring, float crown) =>
        new(-width * Mathf.Cos(fraction * Mathf.Pi), spring + (crown - spring) * Mathf.Sin(fraction * Mathf.Pi));

    private static Vector3 At(float side, float y, float distance) => WorldView.To3(TunnelTerrain.At(distance, side), y);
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
