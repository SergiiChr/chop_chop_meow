using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Tools, paper and other props that lie at the cave finds.</summary>
internal static class CaveFindModels {
    private static readonly StandardMaterial3D Stool = Mat("513321"), StoolDark = Mat("3d291e");
    private static readonly StandardMaterial3D Paper = Vertex(Surface.Flat, .95f);
    private static ArrayMesh? burnedPage, crumpledPage;

    public static Node3D Build(CaveFindKind kind) {
        var root = new Node3D { Name = kind.ToString() };
        switch (kind) {
            case CaveFindKind.Pickaxe:
                var pickaxe = ActorRig.Tool(CaveFinds.Item(kind)!);
                pickaxe.Basis = new Basis(Vector3.Back, Mathf.Pi / 2);
                RestOnFloor(pickaxe, Vector3.Zero);
                root.AddChild(pickaxe);
                break;
            case CaveFindKind.Torch:
                var (torch, flame, _) = ActorRig.Torch();
                flame.Hide();
                RestOnFloor(torch, Vector3.Zero);
                root.AddChild(torch);
                break;
            case CaveFindKind.Diary:
                Book(root);
                break;
            case CaveFindKind.BurnedPage:
                Add(root, burnedPage ??= FoldedPaper(burned: true), Paper, Vector3.Zero);
                break;
            case CaveFindKind.Droppings:
                Droppings(root);
                break;
            case CaveFindKind.CrumpledPage:
                Add(root, crumpledPage ??= FoldedPaper(burned: false), Paper, Vector3.Zero);
                break;
            default: throw new ArgumentOutOfRangeException(nameof(kind));
        }
        return root;
    }

    /// <summary>The model of a thing found in or by the caves.</summary>
    public static CaveFindProp Prop(ThingKind kind) {
        var prop = new CaveFindProp();
        switch (kind) {
            case ThingKind.CrumpledPage:
                prop.Body.AddChild(Build(CaveFindKind.Droppings));
                prop.Page = Build(CaveFindKind.CrumpledPage);
                prop.Page.Position = new Vector3(.25f, .012f, .13f);
                break;
            case ThingKind.CaveDiary: prop.Body.AddChild(Build(CaveFindKind.Diary)); break;
            case ThingKind.CaveAshes:
                prop.Hearth = Campfire();
                prop.Body.AddChild(prop.Hearth.Root);
                prop.Page = Build(CaveFindKind.BurnedPage);
                prop.Page.Position = new Vector3(.30f, .08f, -.19f);
                break;
            case ThingKind.LostPickaxe: prop.Body.AddChild(Build(CaveFindKind.Pickaxe)); break;
            case ThingKind.LostTorch: prop.Body.AddChild(Build(CaveFindKind.Torch)); break;
            default: throw new ArgumentOutOfRangeException(nameof(kind));
        }
        if (prop.Page != null) prop.Body.AddChild(prop.Page);
        return prop;
    }

    /// <summary>The existing fire pit, with flame and light ready for when the cave campfire is relit.</summary>
    public static CampfireProp Campfire() {
        var fire = (CampfireProp)WorldModels.Build(new Thing { Kind = ThingKind.Campfire });
        fire.Fire.Hide();
        return fire;
    }

    public static void Warm(Node3D stage) {
        foreach (var kind in Enum.GetValues<CaveFindKind>()) {
            var model = Build(kind);
            BuildShaders(model);
            stage.AddChild(model);
        }
    }

    /// <summary>Rests the visible meshes on the cave floor after the model has been turned.</summary>
    public static void RestOnFloor(Node3D model, Vector3 at) {
        model.Position = Vector3.Zero;
        model.Position = at + Vector3.Up * (.009f - Lowest(model, Transform3D.Identity));

        static float Lowest(Node3D part, Transform3D parent) {
            if (!part.Visible) return float.PositiveInfinity;
            var place = parent * part.Transform;
            float low = part is MeshInstance3D { Mesh: { } mesh } ? (place * mesh.GetAabb()).Position.Y : float.PositiveInfinity;
            for (int i = 0; i < part.GetChildCount(); i++)
                if (part.GetChild(i) is Node3D child) low = Math.Min(low, Lowest(child, place));
            return low;
        }
    }

    private static void Book(Node3D root) {
        var cover = Cloth("4d2a20");
        var paper = Mat("ddc9a2");
        var ink = Mat("594835");
        for (int side = -1; side <= 1; side += 2) {
            var leaf = Pivot(root, Vector3.Zero, new Vector3(0, 0, side * 6));
            Box(leaf, new Vector3(.155f, .014f, .238f), new Vector3(side * .078f, .009f, 0), cover);
            Box(leaf, new Vector3(.138f, .020f, .212f), new Vector3(side * .073f, .025f, 0), paper);
            for (int line = 0; line < 8; line++) {
                float length = .059f + .029f * Thing.Variation(line + side * side, side + 52);
                float x = side * .072f - (.085f - length) / 2;
                Box(leaf, new Vector3(length, .0012f, .0029f), new Vector3(x, .0357f, -.077f + .021f * line), ink);
            }
        }
        Box(root, new Vector3(.023f, .026f, .246f), new Vector3(0, .011f, 0), cover);
    }

    private static void Droppings(Node3D root) {
        Portion(new(-.095f, .038f, .018f), new(.099f, .050f, .068f), -.7f, StoolDark);
        Portion(new(.014f, .052f, .049f), new(.116f, .059f, .070f), .19f, Stool);
        Portion(new(.069f, .059f, -.051f), new(.073f, .062f, .094f), .34f, StoolDark);
        Portion(new(-.041f, .086f, -.041f), new(.103f, .051f, .063f), -.22f, Stool);
        Portion(new(-.012f, .122f, .018f), new(.064f, .051f, .046f), .72f, Stool);
        Portion(new(.111f, .025f, .112f), new(.046f, .027f, .035f), .34f, StoolDark);

        void Portion(Vector3 at, Vector3 radii, float turn, Material material) {
            var mesh = Sphere(root, 1, at, material, radii, segments: 8);
            mesh.RotateY(turn);
        }
    }

    /// <summary>A ragged edge and soot interrupt the pale sheet in the fire; the paper by the tree is crushed into folds.</summary>
    private static ArrayMesh FoldedPaper(bool burned) {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        const int strips = 6, bands = 4;
        for (int strip = 0; strip < strips; strip++)
            for (int band = 0; band < bands; band++) {
                var a = Point(strip, band); var b = Point(strip + 1, band);
                var c = Point(strip + 1, band + 1); var d = Point(strip, band + 1);
                var tint = burned && band >= bands - 2
                    ? new Color(band == bands - 1 ? "30271f" : "825e3c")
                    : new Color(burned ? "cfc19b" : "ede2c1");
                Face(a, b, c, tint);
                Face(a, c, d, tint.Darkened(.11f * Thing.Variation(strip, band + 241)));
            }
        if (burned) {
            // Two short marks from the writing still show on the part the fire did not reach.
            var ink = new Color("5c4a36");
            Mark(1, .28f, .06f, .91f);
            Mark(1, .63f, .06f, .63f);
            void Mark(int band, float along, float from, float to) {
                for (int i = 1; i < strips - 2; i++) {
                    var a = Point(i, band).Lerp(Point(i, band + 1), along);
                    var b = Point(i + 1, band).Lerp(Point(i + 1, band + 1), along);
                    var fall = Vector3.Back * .004f;
                    a += Vector3.Up * .002f; b += Vector3.Up * .002f;
                    Face(a.Lerp(b, from), b, b + fall, ink);
                    Face(a.Lerp(b, from), b + fall, a.Lerp(b, to * .18f) + fall, ink);
                }
            }
        }
        return mesh.Commit();

        Vector3 Point(int strip, int band) {
            float x = strip / (float)strips - .5f, along = band / (float)bands;
            float rough = Thing.Variation(strip + 9 * band, 618) - .5f;
            if (!burned) {
                float edge = Mathf.Abs(x) * 2;
                return new(x * (.155f - .029f * Mathf.Abs(along - .5f)) + rough * .023f,
                    .012f + .014f * edge + .035f * (rough + .5f), (along - .5f) * .175f + rough * .018f);
            }
            float end = .061f + .044f * (Thing.Variation(strip, 741) - .5f) - .020f * (strip % 2);
            return new(x * .247f + rough * .010f, .012f + .031f * x * x + .006f * along + rough * .008f,
                Mathf.Lerp(-.096f, end, along));
        }
        void Face(Vector3 a, Vector3 b, Vector3 c, Color tint) {
            mesh.SetColor(tint); mesh.SetNormal((c - a).Cross(b - a).Normalized());
            mesh.AddVertex(a); mesh.AddVertex(b); mesh.AddVertex(c);
        }
    }
}
