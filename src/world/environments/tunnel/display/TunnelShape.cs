using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Fractured rock, the dressed stone vault, and the retaining walls at each mouth.</summary>
internal static class TunnelShape {
    private static readonly Color Raw = new("66605a"), Mortar = new("524d45"), Brick = new("78777a"), Moss = new("60634d");
    private const int RingStones = 11, RockRows = 6;
    private const float WideSpring = 1.47f, NarrowSpring = 1.17f;
    internal const float BedEdge = .085f;
    private const float LiningInset = .04f, RibDepth = .075f;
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

    internal static Mesh Shell(float from, float to, bool wide) {
        using var mesh = Begin();
        float w = wide ? TunnelTerrain.WideHalfWidth : TunnelTerrain.NarrowHalfWidth;
        float spring = wide ? WideSpring : NarrowSpring;
        float crown = wide ? TunnelTerrain.WideCeiling : TunnelTerrain.NarrowCeiling;
        bool atCliff = Math.Min(from, TunnelTerrain.Length - to) < 4;
        Wall(-w, 0, spring);
        for (int i = 0; i < RingStones; i++) {
            Vector2 a = Arch(i / (float)RingStones, w, spring, crown), b = Arch((i + 1f) / RingStones, w, spring, crown);
            Strip(a.X, a.Y, b.X, b.Y);
        }
        Wall(w, spring, 0);

        return mesh.Commit();

        void Wall(float x, float low, float high) {
            const int rows = 4;
            for (int j = 0; j < rows; j++)
                Strip(x, Mathf.Lerp(low, high, j / (float)rows), x, Mathf.Lerp(low, high, (j + 1f) / rows));
        }

        void Strip(float ax, float ay, float bx, float by) {
            for (int k = 0; k < RockRows; k++) {
                var a = RockPoint(ax, ay, k); var b = RockPoint(bx, by, k);
                var c = RockPoint(bx, by, k + 1); var d = RockPoint(ax, ay, k + 1);
                if ((k + Mathf.RoundToInt(ay * 5)) % 2 == 0) Quad(mesh, a, b, c, d, Raw, atCliff);
                else Quad(mesh, b, c, d, a, Raw, atCliff);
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

    /// <summary>Bonded courses follow the walls and vault. Each bay starts with a raised arch of wedge stones.</summary>
    internal static Mesh Lining(float from, float to) {
        using var mesh = Begin();
        const int arch = 24;
        const float width = TunnelTerrain.WideHalfWidth - LiningInset, crown = TunnelTerrain.WideCeiling - LiningInset;
        const float rib = .28f, shoulder = .03f;
        // Y in the texture unwraps from one foot of the vault, over its crown, to the opposite foot.
        float around = 0;
        for (int i = 0; i < arch + 2; i++) {
            Vector2 a = Profile(i, 0), b = Profile(i + 1, 0);
            float next = around + a.DistanceTo(b);
            bool entrance = from == 0, exit = to >= TunnelTerrain.Length - .001f;
            if (entrance) EndRing(from);
            Bay(from, entrance ? RibDepth : 0, from + shoulder, RibDepth, 1);
            Bay(from + shoulder, RibDepth, from + rib - shoulder, RibDepth, 1);
            Bay(from + rib - shoulder, RibDepth, from + rib, 0, 1);
            Bay(from + rib, 0, exit ? to - rib : to, 0, 0);
            if (exit) {
                Bay(to - rib, 0, to - rib + shoulder, RibDepth, 1);
                Bay(to - rib + shoulder, RibDepth, to, RibDepth, 1);
                EndRing(to);
            }
            void EndRing(float z) {
                // The exposed course frames the daylight on all three sides of the stone threshold.
                var innerA = Profile(i, RibDepth); var innerB = Profile(i + 1, RibDepth);
                var outerA = Profile(i, -.17f); var outerB = Profile(i + 1, -.17f);
                Course(innerA, innerB, outerB, outerA, around, next, z, z, 1, endRing: true);
            }
            around = next;

            Vector2 Profile(int corner, float inset) {
                if (corner == 0) return new(-width + inset, .045f);
                if (corner == arch + 2) return new(width - inset, .045f);
                return Arch((corner - 1f) / arch, width - inset, WideSpring, crown - inset);
            }

            void Bay(float z0, float inset0, float z1, float inset1, float finish) {
                var p = Profile(i, inset0); var q = Profile(i + 1, inset0);
                var r = Profile(i + 1, inset1); var t = Profile(i, inset1);
                Course(p, q, r, t, around, next, z0, z1, finish);
            }
        }

        // The paving is laid on a shallow crown with a long edging stone at each wall.
        const float border = .27f;
        float u = 0;
        foreach ((float x, float end, float finish) in new[] {
            (width, width - border, 3f), (width - border, 0f, 2f),
            (0f, -width + border, 2f), (-width + border, -width, 3f) }) {
            float next = u + x - end;
            float offset = finish == 3 ? u : border;
            Course(Pavement(x, from), Pavement(end, from), Pavement(end, to), Pavement(x, to),
                u - offset, next - offset, from, to, finish);
            u = next;
        }
        return mesh.Commit();

        static Vector2 Pavement(float side, float along) {
            float apron = Mathf.SmoothStep(0, .7f, Math.Min(along, TunnelTerrain.Length - along));
            return new(side, BedEdge - .023f * Mathf.Abs(side / width) * apron);
        }

        void Course(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float v0, float v1, float z0, float z1, float finish, bool endRing = false) {
            var p = At(a.X, a.Y, z0); var q = At(b.X, b.Y, z0);
            var r = At(c.X, c.Y, z1); var t = At(d.X, d.Y, z1);
            mesh.SetNormal((r - p).Cross(q - p).Normalized());
            mesh.SetUV2(new Vector2(finish, from));
            float u0 = endRing ? from + .015f : z0, u1 = endRing ? from + rib - .015f : z1;
            Vertex(p, u0, v0); Vertex(q, u0, v1); Vertex(r, u1, v1);
            Vertex(p, u0, v0); Vertex(r, u1, v1); Vertex(t, u1, v0);
        }

        void Vertex(Vector3 p, float u, float v) {
            mesh.SetUV(new Vector2(u, v));
            mesh.AddVertex(p);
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
        // The retaining face sits back in the hillside. Its coping and returns extend into undisturbed rock.
        float face = distance - outside * TunnelTerrain.PortalInset, back = face - outside * .55f;
        const float rim = .43f;
        float reach = w + 1.28f, wallTop = crown + .78f;

        for (int side = -1; side <= 1; side += 2) {
            const int courses = 4;
            for (int j = 0; j < courses; j++) {
                float foot = j * spring / courses, top = (j + 1) * spring / courses;
                Block(new Vector2(side * w, foot), new Vector2(side * w, top),
                    new Vector2(side * (w + rim), top), new Vector2(side * (w + rim), foot), j + side * 2, reveal: true);
            }
        }
        for (int i = 0; i < RingStones; i++) {
            float a = i / (float)RingStones, b = (i + 1f) / RingStones;
            Block(Arch(a, w, spring, crown), Arch(b, w, spring, crown),
                Arch(b, w + rim, spring, crown + rim), Arch(a, w + rim, spring, crown + rim), i * 37, reveal: true);
        }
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
                float z = face + outside * a, end = face + outside * b;
                Quad(mesh, At(x, 0, z), At(x, h, z), At(x, h - .21f, end), At(x, 0, end), Tint(Brick, j * 13));
                float outer = x + side * .36f;
                Quad(mesh, At(x, h, z), At(outer, h, z), At(outer, h - .21f, end), At(x, h - .21f, end), Tint(Moss, j * 11));
                Quad(mesh, At(outer, -.08f, end), At(outer, h - .21f, end), At(outer, h, z), At(outer, -.08f, z), Tint(Brick, j * 13));
                if (j == 5) Quad(mesh, At(x, -.08f, end), At(x, h - .21f, end),
                    At(outer, h - .21f, end), At(outer, -.08f, end), Brick);
            }
        }
        return mesh.Commit();

        float OuterAt(float y) => y >= crown + rim ? 0 : (w + rim) * MathF.Sqrt(Math.Max(0,
            1 - MathF.Pow(Math.Max(0, (y - spring) / (crown + rim - spring)), 2)));

        void Block(Vector2 a, Vector2 b, Vector2 c, Vector2 d, int seed, Color? paint = null, bool reveal = false) {
            Vector2 center = (a + b + c + d) * .25f;
            const float joint = .027f;
            var color = Tint(paint ?? Brick, seed);
            Vector2 Inset(Vector2 p) => p.MoveToward(center, joint);
            Vector3 Front(Vector2 p) => Masonry(p, .045f * Hash(seed));
            Vector3 Recess(Vector2 p) => Masonry(p, -.06f);
            Vector3 Masonry(Vector2 p, float projection) {
                // Return the outer stones into the natural slope, keeping the doorway plumb.
                float shoulder = Mathf.SmoothStep(w + .20f, reach - .06f, Math.Abs(p.X));
                float coping = .6f * Mathf.SmoothStep(crown + .12f, wallTop, p.Y);
                float embedded = Math.Max(shoulder, coping);
                float setback = 0;
                if (embedded > 0) {
                    var bank = OnCliff(distance, outside, p, -.12f);
                    float ground = TunnelTerrain.Along(new Vector2(bank.X, bank.Z));
                    setback = Math.Max(0, outside * (face - ground)) * embedded;
                }
                // Out toward the shoulder, bury the last few courses progressively under the bank.
                float rise = p.Y - shoulder * Mathf.SmoothStep(spring, wallTop, p.Y) * .52f;
                return At(p.X, rise, face + outside * (projection - setback));
            }
            var aa = Front(Inset(a)); var bb = Front(Inset(b)); var cc = Front(Inset(c)); var dd = Front(Inset(d));
            Quad(mesh, aa, bb, cc, dd, color);
            Quad(mesh, Recess(a), aa, bb, Recess(b), color.Darkened(.21f));
            Quad(mesh, Recess(b), bb, cc, Recess(c), color.Darkened(.13f));
            Quad(mesh, Recess(c), cc, dd, Recess(d), color.Darkened(.11f));
            Quad(mesh, Recess(d), dd, aa, Recess(a), color.Darkened(.22f));
            Quad(mesh, Recess(a), Recess(b), Recess(c), Recess(d), Mortar);
            if (reveal) Quad(mesh, Recess(a), Recess(b), At(b.X, b.Y, back), At(a.X, a.Y, back), color.Darkened(.15f));
            if (Math.Abs(c.X) >= reach - .001f && Math.Abs(d.X) >= reach - .001f)
                Quad(mesh, Recess(c), Recess(d), IntoBank(d), IntoBank(c), color.Darkened(.12f));
            if (paint.HasValue)
                Quad(mesh, Recess(b), Recess(c), IntoBank(c), IntoBank(b), color);

            Vector3 IntoBank(Vector2 p) {
                var bank = OnCliff(distance, outside, p, -.24f);
                return At(p.X, p.Y, distance + outside * Math.Min((back - distance) * outside,
                    (TunnelTerrain.Along(new Vector2(bank.X, bank.Z)) - distance) * outside));
            }
        }
    }

    private static void RawPortal(SurfaceTool mesh, float distance, float outside, float width, float spring, float crown) {
        const int jamb = 5, arch = 28, edges = jamb * 2 + arch;
        for (int i = 0; i < edges; i++) {
            Vector2 a = Opening(i), b = Opening(i + 1);
            var lipA = Lip(a); var lipB = Lip(b);
            Quad(mesh, Bank(a), Bank(b), lipB, lipA, Raw);
            Quad(mesh, lipA, lipB, Return(b), Return(a), Raw);
        }

        Vector2 Opening(int i) {
            if (i < jamb) return new(-width, Mathf.Lerp(-.10f, spring, i / (float)jamb));
            if (i > jamb + arch) return new(width, Mathf.Lerp(spring, -.10f, (i - jamb - arch) / (float)jamb));
            return Arch((i - jamb) / (float)arch, width, spring, crown);
        }

        Vector2 Outward(Vector2 p) => new Vector2(p.X / width, Math.Max(0, p.Y - spring) / (crown - spring)).Normalized();
        Vector3 Lip(Vector2 p) {
            float chip = CaveNoise.Ground(p.X * 2.6f, p.Y * 2.6f, 17);
            return OnCliff(distance, outside, p - Outward(p) * (.045f + .022f * chip), -.12f);
        }
        Vector3 Bank(Vector2 p) => OnCliff(distance, outside, p + Outward(p) * .18f, -.06f);
        Vector3 Return(Vector2 p) => At(p.X * 1.05f, p.Y * 1.05f, distance - outside * 3.2f);
    }

    /// <summary>Fits a point on the opening to the surface of its cliff, with a small offset along the passage.</summary>
    private static Vector3 OnCliff(float distance, float outside, Vector2 p, float projection) {
        // At foot level, find the cliff rising above the soil on the approach.
        float heightOnCliff = Math.Max(.42f, p.Y);
        float front = -4, back = 6;
        for (int i = 0; i < 12; i++) {
            float depth = (front + back) * .5f;
            var at = TunnelTerrain.At(distance - outside * depth, p.X);
            float height = outside < 0 ? ValleyGround.CliffHeight(at) : BadlandsTerrain.Height(at);
            if (height >= heightOnCliff) back = depth;
            else front = depth;
        }
        return At(p.X, p.Y, distance + outside * (projection - front));
    }

    /// <summary>Solid excavated ground reaching under the soil and the footings at either mouth.</summary>
    internal static Mesh Apron(float mouth, float outside) {
        using var mesh = Begin();
        const int rows = 10, lanes = 12, columns = lanes + 3;
        const float width = TunnelTerrain.WideHalfWidth + 1.65f;
        float tip = mouth + outside * 3.3f, heel = mouth - outside * (TunnelTerrain.PortalInset + .55f);
        for (int row = 0; row <= rows; row++) {
            float along = Mathf.Lerp(Math.Min(tip, heel), Math.Max(tip, heel), row / (float)rows);
            for (int lane = -1; lane <= lanes + 1; lane++) {
                float side = Mathf.Lerp(-width, width, Math.Clamp(lane, 0, lanes) / (float)lanes);
                var at = TunnelTerrain.At(along, side);
                float bank = outside < 0 ? ValleyGround.CliffHeight(at) : BadlandsTerrain.Height(at);
                if (lane < 0 || lane > lanes) {
                    // Expose the bank's cut side beneath the original hillside where the footing meets the slope.
                    mesh.SetColor(Raw);
                    mesh.SetNormal(WorldView.To3(TunnelTerrain.Side * -Math.Sign(side)));
                    float behindWing = Mathf.SmoothStep(0, TunnelTerrain.PortalInset, (mouth - along) * outside);
                    mesh.AddVertex(WorldView.To3(at, Mathf.Lerp(-.012f, Math.Max(-.012f, bank - .045f), behindWing)));
                    continue;
                }
                // The exposed floor takes the local soil where the excavation only skims the original grade.
                float centre = 1 - Mathf.SmoothStep(TunnelTerrain.NarrowHalfWidth - .25f, TunnelTerrain.NarrowHalfWidth, Math.Abs(side));
                float rock = Mathf.SmoothStep(-1.05f, -.05f, (mouth - along) * outside) * Mathf.SmoothStep(.25f, .95f, bank);
                float rise = (1 - Mathf.SmoothStep(.10f, .85f, Math.Abs(along - mouth)))
                    * Mathf.SmoothStep(.025f, .18f, bank);
                mesh.SetColor(new Color(1, 1, 1, rock));
                mesh.SetNormal(Vector3.Up);
                mesh.AddVertex(WorldView.To3(at, Mathf.Lerp(-.012f, BedEdge - .003f, rise * centre)));
            }
        }
        for (int row = 0; row < rows; row++)
            for (int lane = 0; lane < columns - 1; lane++) {
                int a = row * columns + lane, b = a + columns;
                mesh.AddIndex(a); mesh.AddIndex(b); mesh.AddIndex(b + 1);
                mesh.AddIndex(a); mesh.AddIndex(b + 1); mesh.AddIndex(a + 1);
            }
        return mesh.Commit();
    }

    internal static Mesh Daylight(bool wide, bool lined = false) {
        const int sides = 24;
        using var mesh = Begin();
        float width = wide ? TunnelTerrain.WideHalfWidth : TunnelTerrain.NarrowHalfWidth;
        float spring = wide ? WideSpring : NarrowSpring;
        float crown = wide ? TunnelTerrain.WideCeiling : TunnelTerrain.NarrowCeiling;
        if (lined) { width -= LiningInset + RibDepth; crown -= LiningInset + RibDepth; }
        for (int i = 0; i <= sides + 2; i++) {
            var a = Edge(i); var b = Edge((i + 1) % (sides + 3));
            var center = new Vector2(0, 1.15f);
            Add(a, 0); Add(b, 0); Add(center, 1);
        }
        return mesh.Commit();

        Vector2 Edge(int i) => i == 0 ? new Vector2(-width, BedEdge) : i == sides + 2 ? new Vector2(width, BedEdge)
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

    private static void Quad(SurfaceTool mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color paint, bool atCliff = false) {
        Triangle(mesh, a, b, c, paint, atCliff);
        Triangle(mesh, a, c, d, paint, atCliff);
    }

    private static void Triangle(SurfaceTool mesh, Vector3 a, Vector3 b, Vector3 c, Color paint, bool atCliff = false) {
        mesh.SetColor(paint);
        mesh.SetNormal((c - a).Cross(b - a).Normalized());
        Vertex(a); Vertex(b); Vertex(c);

        void Vertex(Vector3 p) {
            if (atCliff) {
                var at = new Vector2(p.X, p.Z);
                float ground = TunnelTerrain.Along(at) < TunnelTerrain.Length * .5f
                    ? ValleyGround.CliffHeight(at) : BadlandsTerrain.Height(at);
                mesh.SetUV(new Vector2(p.Y - ground, 0));
            }
            mesh.AddVertex(p);
        }
    }
}
