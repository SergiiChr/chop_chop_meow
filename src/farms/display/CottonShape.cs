using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Cotton branches, folded leaves and open seed pods. Each quarter of the texture holds a different part.</summary>
internal static class CottonShape {
    public static readonly StandardMaterial3D Foliage = new() {
        AlbedoTexture = GD.Load<Texture2D>("res://assets/models/cotton.svg"),
        Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
        AlphaScissorThreshold = .42f,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        Roughness = .93f,
    };

    public static ArrayMesh Field(int look, int variant) {
        var s = new SurfaceTool();
        s.Begin(Mesh.PrimitiveType.Triangles);
        var random = new RandomNumberGenerator();
        bool young = look == Farms.CottonShoot, ripe = look == Farms.RipeCotton;
        float scale = young ? .32f : ripe ? 1 : .78f;
        for (int row = 0; row < 4; row++)
            for (int i = 0; i < 4; i++) {
                random.Seed = (ulong)(1753 + variant * 401 + row * 4 + i);
                float turn = random.RandfRange(0, Mathf.Tau);
                float height = random.RandfRange(.65f, .82f) * scale;
                var root = new Vector3((i - 1.5f) * 1.33f + random.RandfRange(-.12f, .12f), .078f, FarmShape.RowZ(row * 2 + 1 + row / 2));
                var top = root + Vector3.Up * height + Direction(turn) * (.13f * scale);
                Stem(s, root, top, .028f * scale, ripe);
                for (int k = 0; k < 8; k++) {
                    float angle = turn + k * 2.4f;
                    var baseAt = root.Lerp(top, .18f + k * .093f);
                    var length = scale * random.RandfRange(.58f, .73f) * (1 - k * .04f);
                    if (!young || k % 2 == 0)
                        Leaves(s, baseAt, angle, length, random.RandfRange(.08f, .6f), k < 5, k % 2 == 0);
                }
                if (young) continue;
                if (ripe) Boll(s, top, Vector3.Up, .198f, turn);
                for (int side = 0; side < 2; side++) {
                    float angle = turn + 1.6f + side * 2.96f;
                    var across = Direction(angle);
                    var start = root.Lerp(top, .24f + side * .14f);
                    var end = root.Lerp(top, .67f + side * .14f) + across * (scale * random.RandfRange(.33f, .46f));
                    Stem(s, start, end, .017f * scale, ripe);
                    var fork = start.Lerp(end, .77f);
                    Leaves(s, fork, angle + .96f, .35f * scale, .18f, false, false);
                    Leaves(s, fork, angle - .96f, .36f * scale, .28f, false, false);
                    float radius = random.RandfRange(.156f, .191f);
                    if (ripe) Boll(s, end, (Vector3.Up + across * .67f).Normalized(), radius, angle);
                }
            }
        return s.Commit();
    }

    private static Vector3 Direction(float turn) => new(MathF.Cos(turn), 0, MathF.Sin(turn));

    private static void Stem(SurfaceTool s, Vector3 root, Vector3 tip, float radius, bool ripe) {
        // Sample the middle of the dry husk or the green leaf for the stalk.
        s.SetUV(ripe ? new Vector2(.75f, .75f) : new Vector2(.25f, .25f));
        s.SetColor(Colors.White);
        for (int i = 0; i < 3; i++) {
            var a = Direction(i * Mathf.Tau / 3);
            var b = Direction((i + 1) * Mathf.Tau / 3);
            s.SetNormal((a + b).Normalized());
            s.AddVertex(root + a * radius); s.AddVertex(root + b * radius); s.AddVertex(tip + a * radius * .4f);
            s.AddVertex(root + b * radius); s.AddVertex(tip + b * radius * .4f); s.AddVertex(tip + a * radius * .4f);
        }
    }

    /// <summary>A spray of leaves or a single blade bent along its midrib, with older leaves lower and darker.</summary>
    private static void Leaves(SurfaceTool s, Vector3 at, float angle, float length, float rise, bool spray, bool folded) {
        var along = Direction(angle);
        var across = along.Cross(Vector3.Up);
        var normal = (Vector3.Up - along * rise).Normalized();
        var tip = at + (along + Vector3.Up * rise) * length;
        float width = length * (spray ? .68f : .5f);
        s.SetColor(spray ? new Color("a7c6a0") : new Color("fff3ab"));
        int panels = folded ? 2 : 1;
        for (int i = 0; i < panels; i++) {
            float left = i * 2f / panels - 1, right = left + 2f / panels;
            Vertex(left, false); Vertex(left, true); Vertex(right, true);
            Vertex(left, false); Vertex(right, true); Vertex(right, false);
        }

        void Vertex(float side, bool outer) {
            var bend = folded ? MathF.Abs(side) * .28f : 0;
            s.SetNormal((normal + across * (side * .3f)).Normalized());
            s.SetUV(new Vector2((spray ? .75f : .25f) + side * .246f, outer ? .005f : .496f));
            s.AddVertex((outer ? tip : at) + (across * side - Vector3.Up * bend) * width);
        }
    }

    /// <summary>Three tufts lean out of the split husk, with a fourth filling the crown.</summary>
    private static void Boll(SurfaceTool s, Vector3 at, Vector3 up, float radius, float turn) {
        s.SetColor(Colors.White);
        var x = Direction(turn).Slide(up).Normalized();
        var z = x.Cross(up);
        for (int i = 0; i < 3; i++) {
            float angle = i * Mathf.Tau / 3;
            var outwards = x * MathF.Cos(angle) + z * MathF.Sin(angle);
            var across = outwards.Cross(up);
            var face = (outwards + up * .59f).Normalized();
            Tuft(at + (outwards * .47f + up * .8f) * radius, face, across, .91f);

            // Opposite each tuft, a husk cups the gap between the other two.
            var middle = at + (up * .46f - outwards * .96f) * radius;
            var edge = across * (.74f * radius);
            var tip = at + (up * (1.16f + i * .09f) - outwards * 1.25f) * radius;
            s.SetNormal((-outwards - up * .48f).Normalized());
            s.SetUV(new Vector2(.75f, .98f)); s.AddVertex(at - up * (.12f * radius));
            s.SetUV(new Vector2(.54f, .76f)); s.AddVertex(middle - edge);
            s.SetUV(new Vector2(.96f, .76f)); s.AddVertex(middle + edge);
            s.SetNormal(-outwards);
            s.SetUV(new Vector2(.75f, .52f)); s.AddVertex(tip);
            s.SetUV(new Vector2(.96f, .76f)); s.AddVertex(middle + edge);
            s.SetUV(new Vector2(.54f, .76f)); s.AddVertex(middle - edge);
        }
        Tuft(at + (up * 1.31f + x * .06f) * radius, (up + x * .21f).Normalized(), z, .82f);

        void Tuft(Vector3 center, Vector3 normal, Vector3 across, float size) {
            var vertical = across.Cross(normal);
            var bulge = center + normal * (size * radius * .62f);
            for (int i = 0; i < 4; i++) {
                Corner(i); Corner((i + 1) % 4);
                s.SetUV(new Vector2(.25f, .75f)); s.SetNormal(normal); s.AddVertex(bulge);
            }

            void Corner(int index) {
                float a = index is 0 or 3 ? -1 : 1;
                float b = index < 2 ? -1 : 1;
                var offset = a * across + b * vertical;
                s.SetUV(new Vector2(.25f + a * .247f, .75f - b * .247f));
                s.SetNormal((normal * .96f + offset).Normalized());
                s.AddVertex(center + offset * (size * radius));
            }
        }
    }
}
