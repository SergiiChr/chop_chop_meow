using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The nettle's model: a clump of eight waist-high stems built in code, each with pairs of leaves cut out of the texture
/// of Poly Haven's photoscanned nettle plant and strings of flowers hanging under its upper leaves.
/// The item's icon and heaps are the scan's own sprigs, baked by tools/nettle_models.py, which share that texture.
/// </summary>
internal static class NettleShape {
    private const string Folder = "res://assets/models/nettle/";
    /// <summary>How many times its scanned size a sprig of the item stands: the tallest, 21 cm as scanned, comes to 71 cm.</summary>
    public const float Scale = 3.4f;
    private const int Stems = 8, Looks = 3, Nodes = 6, Size = 512;
    // How much lighter and how much greener the scan's leaves are drawn, and the flower strings' colour.
    private const float Lighter = 1.6f, Greener = .03f;
    private static readonly Color Flowers = new(.86f, .84f, .42f);
    // Two squares of 4 pixels a side, painted in an empty corner of the texture, that the stems and flower strings take their flat colours from at their middles.
    private static readonly Vector2I StemSpot = new(0, 0), FlowerSpot = new(4, 0);
    /// <summary>The texture's leaves, each from where its stalk meets the blade to its tip, and half its width, in pixels.</summary>
    private static readonly (Vector2 Base, Vector2 Tip, float HalfWidth)[] Blades = [
        (new(248, 430), new(248, 322), 55), (new(92, 75), new(10, 70), 45), (new(268, 112), new(178, 140), 45),
        (new(97, 325), new(12, 320), 42), (new(292, 212), new(318, 290), 38),
    ];
    /// <summary>The leaves, lighter than scanned, with the stems' and flowers' colours, seen from both sides.</summary>
    public static readonly StandardMaterial3D Leaves = new() {
        AlbedoTexture = Texture(),
        Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
        AlphaScissorThreshold = .5f,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        Roughness = .8f,
    };
    private static readonly ArrayMesh?[] plants = new ArrayMesh?[Looks];

    /// <summary>One scanned sprig at its scanned size, standing on its origin: `tall_a` for the item's icon or `small_b` for its heaps.</summary>
    public static ArrayMesh Sprig(string name) => GD.Load<ArrayMesh>($"{Folder}nettle_plant_{name}.res");

    /// <summary>The scan's texture with its leaves lightened, and the stem and flower colours painted in its empty corner.</summary>
    private static ImageTexture Texture() {
        var image = GD.Load<Texture2D>(Folder + "nettle_plant.png").GetImage();
        image.ClearMipmaps();
        image.Convert(Image.Format.Rgba8);
        // Recoloured in one array rather than pixel by pixel through the engine, which is half a million calls.
        byte[] data = image.GetData();
        for (int i = 0; i < data.Length; i += 4) {
            var c = Color.Color8(data[i], data[i + 1], data[i + 2]);
            var lit = Color.FromHsv((c.H + Greener) % 1, c.S, Math.Min(1, c.V * Lighter));
            (data[i], data[i + 1], data[i + 2]) = ((byte)lit.R8, (byte)lit.G8, (byte)lit.B8);
        }
        image.SetData(image.GetWidth(), image.GetHeight(), false, Image.Format.Rgba8, data);
        image.FillRect(new Rect2I(StemSpot, new Vector2I(4, 4)), image.GetPixel(248, 380));
        image.FillRect(new Rect2I(FlowerSpot, new Vector2I(4, 4)), Flowers);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>A nettle plant as it stands in the world, in one of three looks by its id.</summary>
    public static ArrayMesh Plant(int look) {
        look = Math.Abs(look) % Looks;
        if (plants[look] is ArrayMesh built) return built;
        var random = new RandomNumberGenerator { Seed = (ulong)look * 7919 + 1 };
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        for (int s = 0; s < Stems; s++) {
            // The stems stand round the first in a sunflower spiral and lean outwards, the outer ones further.
            float turn = look * 1.3f + s * 2.399963f + random.RandfRange(-.3f, .3f), spread = s == 0 ? 0 : .07f + .13f * MathF.Sqrt(s / (float)Stems);
            var outward = new Vector3(MathF.Sin(turn), 0, MathF.Cos(turn));
            var foot = outward * spread;
            float height = random.RandfRange(.85f, 1.05f), lean = s == 0 ? .04f : random.RandfRange(.1f, .22f);
            Vector3 At(float t) => foot + Vector3.Up * height * t + outward * lean * t * t;
            Stem(tool, At);
            float pairTurn = random.Randf() * MathF.Tau;
            for (int n = 0; n < Nodes; n++) {
                // Each pair of leaves stands across the pair below it, and they get smaller towards the top.
                float t = .3f + .68f * n / (Nodes - 1), length = Mathf.Lerp(.17f, .07f, n / (float)(Nodes - 1));
                for (int side = 0; side < 2; side++) {
                    float a = pairTurn + n * MathF.PI / 2 + side * MathF.PI;
                    var away = new Vector3(MathF.Sin(a), 0, MathF.Cos(a));
                    Leaf(tool, At(t), away, length, Blades[random.RandiRange(0, Blades.Length - 1)], side == 1, n == Nodes - 1);
                    if (n is >= 2 and <= 4) FlowerString(tool, At(t), away, random.RandfRange(.09f, .15f));
                }
            }
        }
        tool.GenerateNormals();
        return plants[look] = tool.Commit();
    }

    /// <summary>A thin three-sided stem in three lengths, narrowing to the top.</summary>
    private static void Stem(SurfaceTool tool, Func<float, Vector3> at) {
        const int Segments = 3;
        var uv = Middle(StemSpot);
        Vector3 Ring(float t, int corner) {
            float a = corner * MathF.Tau / 3, r = Mathf.Lerp(.009f, .004f, t);
            return at(t) + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * r;
        }
        for (int i = 0; i < Segments; i++) {
            float t0 = i / (float)Segments, t1 = (i + 1) / (float)Segments;
            for (int k = 0; k < 3; k++)
                Quad(tool, Ring(t0, k), Ring(t0, k + 1), Ring(t1, k + 1), Ring(t1, k), uv, uv, uv, uv);
        }
    }

    /// <summary>One leaf from a stem, rising from it and bending down towards its tip, folded a little along its middle.</summary>
    private static void Leaf(SurfaceTool tool, Vector3 from, Vector3 away, float length, (Vector2 Base, Vector2 Tip, float HalfWidth) blade, bool mirror, bool top) {
        var axis = blade.Tip - blade.Base;
        var across = new Vector2(-axis.Y, axis.X).Normalized() * blade.HalfWidth * (mirror ? -1 : 1);
        float halfWidth = length * blade.HalfWidth / axis.Length();
        var side = Vector3.Up.Cross(away).Normalized();
        // The top pair stands up more steeply, and the others droop at their tips.
        float rise = top ? 1.1f : .45f, droop = top ? .5f : .8f;
        var points = new Vector3[3, 3];
        var uvs = new Vector2[3, 3];
        for (int i = 0; i < 3; i++) {
            float u = i / 2f;
            var spine = from + away * (.015f + length * u) + Vector3.Up * length * (rise * u - droop * u * u);
            for (int j = 0; j < 3; j++) {
                float v = j - 1;
                points[i, j] = spine + side * halfWidth * v + Vector3.Up * halfWidth * .2f * (1 - MathF.Abs(v));
                uvs[i, j] = (blade.Base + axis * u + across * v) / Size;
            }
        }
        for (int i = 0; i < 2; i++)
            for (int j = 0; j < 2; j++)
                Quad(tool, points[i, j], points[i, j + 1], points[i + 1, j + 1], points[i + 1, j], uvs[i, j], uvs[i, j + 1], uvs[i + 1, j + 1], uvs[i + 1, j]);
    }

    /// <summary>A string of flowers hanging from where a leaf meets the stem: a narrow strip that arches out and falls.</summary>
    private static void FlowerString(SurfaceTool tool, Vector3 from, Vector3 away, float length) {
        var uv = Middle(FlowerSpot);
        var side = Vector3.Up.Cross(away).Normalized() * .018f;
        Vector3 At(float u) => from + away * (.03f + .04f * u) + Vector3.Up * (.02f - length * u * u);
        for (int i = 0; i < 3; i++) {
            Vector3 a = At(i / 3f), b = At((i + 1) / 3f);
            Quad(tool, a - side, a + side, b + side, b - side, uv, uv, uv, uv);
        }
    }

    private static Vector2 Middle(Vector2I corner) => (corner + new Vector2(2, 2)) / Size;

    private static void Quad(SurfaceTool tool, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud) {
        tool.SetUV(ua); tool.AddVertex(a); tool.SetUV(ub); tool.AddVertex(b); tool.SetUV(uc); tool.AddVertex(c);
        tool.SetUV(ua); tool.AddVertex(a); tool.SetUV(uc); tool.AddVertex(c); tool.SetUV(ud); tool.AddVertex(d);
    }
}
