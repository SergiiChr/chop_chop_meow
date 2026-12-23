using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The Workshop's fixed fittings, joined into one mesh per surface and shared by the plan, icon and buildings.</summary>
internal static class WorkshopShape {
    private const string Pine = "c59055", Oak = "99633d", Birch = "e1b17a", Iron = "39464b", Steel = "97a8a9", Paint = "d86132";
    internal const float GantryHeight = 3.62f;
    internal const float RailTop = .052f;
    private const float RailOffset = .28f;
    private static readonly Material lumber = Vertex(Surface.Wood, .88f);
    private static readonly StandardMaterial3D metal = Vertex(Surface.Metal, .56f, .31f);
    private static readonly Material stone = Vertex(Surface.Stone, .95f);
    private static readonly Vector3[] cube = UnitCube();
    private static ArrayMesh? frame, hardware, footings;

    private static Vector3[] UnitCube() {
        using var box = new BoxMesh { Size = Vector3.One };
        return box.GetFaces();
    }

    internal static void Build(Node3D body) {
        if (frame == null) {
            // The undersides of the folded sheets are visible from inside the bay.
            metal.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            using var wood = Begin();
            using var steel = Begin();
            using var baseBlocks = Begin();
            Floor(wood, steel, baseBlocks);
            Posts(wood, steel, baseBlocks);
            Shelter(wood, steel);
            ReceivingShelf(wood, steel);
            Hoist(steel);
            frame = wood.Commit();
            hardware = steel.Commit();
            footings = baseBlocks.Commit();
        }
        Add(body, frame, lumber, Vector3.Zero);
        Add(body, hardware!, metal, Vector3.Zero);
        Add(body, footings!, stone, Vector3.Zero);
    }

    private static void Floor(SurfaceTool wood, SurfaceTool steel, SurfaceTool blocks) {
        var floor = WorkshopSite.Floor;
        Box(blocks, new(floor.Size.X, .11f, floor.Size.Y), new(0, WorkshopSite.FloorTop - .055f, 0), "8e8776");
        // Only the tops of the boards and sleepers show above the bed.
        void Board(Vector3 corner, float width, float depth) {
            var across = Vector3.Right * width;
            var along = Vector3.Back * depth;
            Triangle(wood, corner, corner + across, corner + along);
            Triangle(wood, corner + along, corner + across, corner + across + along);
        }
        // The plank floor leaves room for the builder on either side of the track.
        string[] boards = ["a77a51", "b2875e", "966e4b", "ba9168", "a77a51", "9c7552", "b4875e"];
        const int rows = 22;
        float back = WorkshopSite.BackWall.End.Y;
        float length = floor.End.Y - back;
        float step = length / rows;
        for (int i = 0; i < rows; i++) {
            float width = 3.7f + (i * 7 % 5) * .037f;
            float z = back + (i + .5f) * step;
            var corner = new Vector3((i % 3 - 1) * .03f - width / 2, WorkshopSite.FloorTop + .008f, z - step / 2 + .009f);
            wood.SetColor(new Color(boards[i % boards.Length]));
            Board(corner, width, step - .018f);
        }
        float center = back + length / 2;
        // The mine cart runs on 5 cm rails, 56 cm apart from center to center.
        wood.SetColor(new Color("6e4a2e"));
        for (int i = 0; i < 14; i++) {
            var corner = new Vector3(-.4f, WorkshopSite.FloorTop + .012f, center + (i - 6.5f) * .55f - .07f);
            Board(corner, .8f, .14f);
        }
        foreach (float x in (ReadOnlySpan<float>)[-RailOffset, RailOffset])
            Box(steel, new(.05f, .05f, length), new(x, RailTop - .025f, center), Steel);
    }

    internal static float PostHeight(float z) => z > 3 ? WorkshopSite.OpeningHeight : z < -3 ? 2.55f : GantryHeight;

    private static void Posts(SurfaceTool wood, SurfaceTool steel, SurfaceTool blocks) {
        foreach (var post in WorkshopSite.Posts) {
            var at = post.GetCenter();
            float height = PostHeight(at.Y);
            float foot = post.Size.X + 2 * WorkshopSite.PostFooting;
            Box(blocks, new(foot, .28f, foot), new(at.X, .14f, at.Y), "b3aa94");
            Box(wood, new(post.Size.X, height - .28f, post.Size.Y), new(at.X, (height + .28f) / 2, at.Y), Oak);
            Box(steel, new(.32f, .22f, .32f), new(at.X, .36f, at.Y), Iron);
        }
        Box(wood, new(5.18f, .26f, .29f), new(0, WorkshopSite.OpeningHeight + .13f, 4.02f), Pine);
        foreach (float side in (ReadOnlySpan<float>)[-1, 1]) {
            Box(wood, new(.18f, .76f, .19f), new(1.99f * side, 2.85f, 4.02f), Oak, new(0, 0, 45 * side));
            Box(steel, new(.21f, .5f, .035f), new(2.24f * side, 3.015f, 4.18f), Iron);
            foreach (float y in (ReadOnlySpan<float>)[2.89f, 3.15f])
                Box(steel, new(.082f, .082f, .04f), new(2.24f * side, y, 4.205f), Steel, new(0, 0, 20));
            // The tall posts take the hoist load. Both knees finish above head height.
            Box(wood, new(.19f, 1.45f, .22f), new(2.92f * side, 3.12f, .05f), Pine, new(0, 0, 45 * side));
            Box(steel, new(.33f, .15f, .33f), new(3.43f * side, 3.51f, .05f), Iron);
            Box(wood, new(.18f, .19f, 4.43f), new(3.43f * side, 2.49f, -1.99f), Oak);
            Box(wood, new(.14f, 1.18f, .16f), new(3.43f * side, 2.08f, -.36f), Pine, new(-45, 0, 0));
        }
    }

    private static void Shelter(SurfaceTool wood, SurfaceTool steel) {
        for (int row = 0; row < 7; row++) {
            Box(wood, new(6.84f, .265f, .1f), new(0, .18f + row * .28f, -4.06f), row % 3 == 0 ? Pine : "ab7647");
            if (row < 4) Box(wood, new(.1f, .245f, 8.08f), new(-3.45f, .16f + row * .27f, -.04f), row % 2 == 0 ? "b48355" : Oak);
        }
        // The last fence boards are screwed to a short upright by the entrance.
        Box(wood, new(.16f, 1.18f, .17f), new(-3.43f, .59f, 3.91f), Oak);
        Box(wood, new(.09f, .14f, 3.95f), new(-3.37f, .56f, 2), Pine, new(-12, 0, 0));
        foreach (float x in (ReadOnlySpan<float>)[-1.65f, 1.65f])
            Box(wood, new(.17f, 2.52f, .15f), new(x, 1.26f, -4.02f), Oak);
        Box(wood, new(7.14f, .17f, .2f), new(0, 2.54f, -4.02f), Pine);
        Box(wood, new(7.14f, .19f, .18f), new(0, 2.66f, -2.55f), Pine);
        foreach (float x in (ReadOnlySpan<float>)[-3.43f, -1.65f, 0, 1.65f, 3.43f])
            Box(wood, new(.13f, .15f, 2.01f), new(x, 2.777f, -3.3f), Oak, new(-5, 0, 0));
        // Reclaimed sheets overlap the rafters. Two longer offcuts shelter the receiving shelf.
        string[] sheets = ["537d7a", "749994", "a75939", "9ca9a2", "819893", "72938e", "517976", "648a85"];
        for (int i = 0; i < sheets.Length; i++) {
            float end = (i < 2 ? -.86f : -2.34f) + (i % 3) * .055f;
            float x = -3.68f + i * .92f;
            for (int fold = 0; fold < 10; fold++) {
                float left = x + fold * .092f, right = left + .092f;
                float rise = fold % 2 == 0 ? .035f : 0;
                static Vector3 Edge(float across, float z, float rib) => new(across, 2.77f + (z + 4.25f) * .0875f + rib, z);
                var a = Edge(left, -4.25f, rise);
                var b = Edge(right, -4.25f, .035f - rise);
                var c = Edge(right, end, .035f - rise);
                var d = Edge(left, end, rise);
                steel.SetColor(new Color(sheets[i]));
                Triangle(steel, a, b, c);
                Triangle(steel, a, c, d);
            }
        }
        Box(wood, new(.13f, .17f, 1.72f), new(-1.96f, 2.904f, -1.73f), Oak, new(-5, 0, 0));
        Box(wood, new(.13f, .17f, 1.72f), new(-3.43f, 2.904f, -1.73f), Oak, new(-5, 0, 0));
        ToolRack(wood, steel);
    }

    private static void ToolRack(SurfaceTool wood, SurfaceTool steel) {
        // On the low wall a pair of uprights carry the tool rail and a coil of hose.
        foreach (float z in (ReadOnlySpan<float>)[.58f, 3.48f])
            Box(wood, new(.12f, 1.8f, .12f), new(-3.46f, .9f, z), Oak);
        Box(wood, new(.12f, .24f, 3.2f), new(-3.36f, 1.61f, 2.03f), Birch);
        for (int i = 0; i < 3; i++) {
            float z = .96f + i * .52f;
            float length = .64f + i * .13f;
            Box(wood, new(.075f, length, .075f), new(-3.25f, 1.63f - length / 2, z), i == 1 ? Paint : Birch);
            Box(steel, new(.14f, .135f, i == 2 ? .38f : .25f), new(-3.25f, 1.63f, z), i == 1 ? Steel : Iron);
        }
        Box(steel, new(.25f, .08f, .08f), new(-3.26f, 1.56f, 2.94f), Iron);
        for (int i = 0; i < 12; i++) {
            float angle = i * Mathf.Tau / 12;
            var center = new Vector3(-3.24f, 1.24f + .34f * MathF.Cos(angle), 2.94f + .34f * MathF.Sin(angle));
            Box(steel, new(.13f, .095f, .21f), center, "b44a29", new(i * 30, 0, 0));
        }
        Box(steel, new(.066f, .91f, .066f), new(-3.21f, .81f, 3.29f), Paint, new(6, 0, 0));
    }

    private static void ReceivingShelf(SurfaceTool wood, SurfaceTool steel) {
        var shelf = WorkshopSite.ReceivingShelf;
        var at = shelf.GetCenter();
        Box(wood, new(shelf.Size.X, .1f, shelf.Size.Y), new(at.X, WorkshopSite.ShelfTop - .05f, at.Y), Birch);
        foreach (float x in (ReadOnlySpan<float>)[-3.3f, -2.54f])
            foreach (float z in (ReadOnlySpan<float>)[-2.72f, -1.08f])
                Box(wood, new(.12f, .75f, .12f), new(x, .38f, z), Oak);
        Box(steel, new(.67f, .48f, 1.38f), new(at.X, .46f, at.Y), "a43728");
        foreach (float y in (ReadOnlySpan<float>)[.36f, .57f]) {
            Box(steel, new(.04f, .184f, 1.32f), new(-2.57f, y, at.Y), Paint);
            Box(steel, new(.065f, .036f, .57f), new(-2.53f, y + .035f, at.Y), Steel);
        }
    }

    private static void Hoist(SurfaceTool steel) {
        Box(steel, new(7.32f, .3f, .11f), new(0, GantryHeight + .16f, .05f), "b44a29");
        foreach (float y in (ReadOnlySpan<float>)[GantryHeight, GantryHeight + .32f])
            Box(steel, new(7.32f, .06f, .31f), new(0, y, .05f), Paint);
        // Park the tackle past the widest assembly, even with the hook lowered.
        const float x = 2.23f;
        Box(steel, new(.54f, .34f, .43f), new(x, GantryHeight - .08f, .05f), Iron);
        foreach (float wheel in (ReadOnlySpan<float>)[x - .17f, x + .17f])
            Box(steel, new(.115f, .115f, .49f), new(wheel, GantryHeight, .05f), Steel, new(0, 0, 45));
        Box(steel, new(.36f, .26f, .28f), new(x, GantryHeight - .34f, .05f), "edab38");
        foreach (float cable in (ReadOnlySpan<float>)[x - .09f, x + .09f])
            Box(steel, new(.032f, .86f, .032f), new(cable, 2.73f, .05f), Iron);
        Box(steel, new(.25f, .23f, .2f), new(x, 2.27f, .05f), "edab38");
        Box(steel, new(.07f, .26f, .07f), new(x, 2.07f, .05f), Iron);
        Box(steel, new(.2f, .066f, .07f), new(x - .067f, 1.95f, .05f), Iron);
        Box(steel, new(.06f, .12f, .07f), new(x - .15f, 2, .05f), Iron, new(0, 0, 14));
    }

    private static SurfaceTool Begin() {
        var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        return surface;
    }

    private static void Box(SurfaceTool mesh, Vector3 size, Vector3 at, string tint, Vector3 degrees = default) {
        var basis = Basis.FromEuler(degrees * (Mathf.Pi / 180)).ScaledLocal(size);
        mesh.SetColor(new Color(tint));
        for (int i = 0; i < cube.Length; i += 3)
            Triangle(mesh, at + basis * cube[i], at + basis * cube[i + 1], at + basis * cube[i + 2]);
    }

    private static void Triangle(SurfaceTool mesh, Vector3 a, Vector3 b, Vector3 c) {
        mesh.SetNormal((c - a).Cross(b - a).Normalized());
        mesh.AddVertex(a); mesh.AddVertex(b); mesh.AddVertex(c);
    }
}
